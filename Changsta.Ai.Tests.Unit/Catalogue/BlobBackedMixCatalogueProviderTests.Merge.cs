using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Changsta.Ai.Core.Domain;
using Changsta.Ai.Infrastructure.Services.Azure.Catalogue;
using Changsta.Ai.Infrastructure.Services.Azure.Diagnostics;
using FluentAssertions;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;

namespace Changsta.Ai.Tests.Unit.Catalogue
{
    public sealed partial class BlobBackedMixCatalogueProviderTests
    {
        [Test]
        public async Task GetLatestAsync_serialises_concurrent_cold_rebuilds_into_one()
        {
            // Two concurrent cold callers on the same (singleton) instance must rebuild only once:
            // the rebuild semaphore serialises them and the post-acquire cache re-check dedups the
            // second. See issue #56.
            var repo = new StubBlobRepository { BlobMixes = new[] { MakeMix("1", "https://sc.test/1") } };
            var inner = new DelayingMixCatalogueProvider(Array.Empty<Mix>(), TimeSpan.FromMilliseconds(100));
            var provider = new BlobBackedMixCatalogueProvider(
                inner,
                repo,
                new MemoryCache(new MemoryCacheOptions()),
                new IncrementingCacheInvalidator(),
                NullLogger<BlobBackedMixCatalogueProvider>.Instance,
                new Dictionary<string, double>(),
                enrichmentRepository: null,
                moodWeightEnricher: null);

            Task<IReadOnlyList<Mix>> first = provider.GetLatestAsync(200, CancellationToken.None);
            Task<IReadOnlyList<Mix>> second = provider.GetLatestAsync(200, CancellationToken.None);
            await Task.WhenAll(first, second);

            repo.ReadCallCount.Should().Be(1);
            inner.CallCount.Should().Be(1);
        }

        [Test]
        public async Task GetLatestAsync_after_delete_does_not_resurrect_mix_absent_from_rss()
        {
            // Models the delete-then-refresh flow (issue #89): a mix removed from the blob and no
            // longer in the RSS window must not reappear after a cache-invalidating refresh.
            Mix keep = MakeMix("keep", "https://sc.test/keep");
            Mix doomed = MakeMix("doomed", "https://sc.test/doomed");

            var repo = new StubBlobRepository { BlobMixes = new[] { keep, doomed } };
            var invalidator = new IncrementingCacheInvalidator();
            var provider = new BlobBackedMixCatalogueProvider(
                new StubMixCatalogueProvider(Array.Empty<Mix>()),
                repo,
                new MemoryCache(new MemoryCacheOptions()),
                invalidator,
                NullLogger<BlobBackedMixCatalogueProvider>.Instance,
                new Dictionary<string, double>(),
                enrichmentRepository: null,
                moodWeightEnricher: null);

            IReadOnlyList<Mix> initial = await provider.GetLatestAsync(200, CancellationToken.None);
            initial.Select(m => m.Id).Should().Contain(new[] { "keep", "doomed" });

            // Admin delete removes it from the blob and invalidates the cache.
            repo.BlobMixes = new[] { keep };
            invalidator.Invalidate();

            IReadOnlyList<Mix> afterDelete = await provider.GetLatestAsync(200, CancellationToken.None);
            afterDelete.Select(m => m.Id).Should().Contain("keep");
            afterDelete.Select(m => m.Id).Should().NotContain("doomed");
        }

        [Test]
        public async Task GetLatestAsync_merges_blob_and_rss_rss_wins_on_url_collision()
        {
            var blobMix = MakeMix("1", "https://sc.test/mix-1", "Old Title");
            var rssMix = MakeMix("1", "https://sc.test/mix-1", "Updated Title");

            var sut = BuildSut(
                blobMixes: new[] { blobMix },
                rssMixes: new[] { rssMix });

            var result = await sut.GetLatestAsync(10, CancellationToken.None);

            Assert.That(result, Has.Count.EqualTo(1));
            Assert.That(result[0].Title, Is.EqualTo("Updated Title"));
        }

        [Test]
        public async Task GetLatestAsync_first_run_empty_blob_returns_rss_and_writes_blob()
        {
            var rssMix = MakeMix("1", "https://sc.test/mix-1");
            var blobRepo = new StubBlobRepository();

            var sut = BuildSut(
                blobRepo: blobRepo,
                blobMixes: Array.Empty<Mix>(),
                rssMixes: new[] { rssMix });

            var result = await sut.GetLatestAsync(10, CancellationToken.None);

            Assert.That(result, Has.Count.EqualTo(1));
            Assert.That(blobRepo.WriteCallCount, Is.EqualTo(1));
            Assert.That(blobRepo.WrittenMixes, Has.Count.EqualTo(1));
        }

        [Test]
        public async Task GetLatestAsync_blob_write_failure_returns_refreshed_catalog()
        {
            var rssMix = MakeMix("1", "https://sc.test/mix-1");
            var blobRepo = new StubBlobRepository
            {
                WriteException = new InvalidOperationException("write unavailable"),
            };
            var logger = new ListLogger<BlobBackedMixCatalogueProvider>();

            var sut = BuildSut(
                blobRepo: blobRepo,
                blobMixes: Array.Empty<Mix>(),
                rssMixes: new[] { rssMix },
                logger: logger);

            var result = await sut.GetLatestAsync(10, CancellationToken.None);

            Assert.That(result, Has.Count.EqualTo(1));
            Assert.That(result[0].Url, Is.EqualTo("https://sc.test/mix-1"));
            Assert.That(blobRepo.WriteCallCount, Is.EqualTo(1));
            Assert.That(
                logger.Entries.Any(e => e.Level == LogLevel.Warning
                    && e.Message.Contains("Blob catalog write failed", StringComparison.Ordinal)),
                Is.True);
        }

        [Test]
        public async Task GetLatestAsync_rss_failure_falls_back_to_blob_only()
        {
            var blobMix = MakeMix("1", "https://sc.test/mix-1");
            var blobRepo = new StubBlobRepository { BlobMixes = new[] { blobMix } };

            var sut = BuildSut(
                blobRepo: blobRepo,
                rssException: new HttpRequestException("RSS down"));

            var result = await sut.GetLatestAsync(10, CancellationToken.None);

            Assert.That(result, Has.Count.EqualTo(1));
            Assert.That(result[0].Url, Is.EqualTo("https://sc.test/mix-1"));
            Assert.That(blobRepo.WriteCallCount, Is.EqualTo(0));
        }

        [Test]
        public void GetLatestAsync_propagates_cancellation_instead_of_swallowing_it()
        {
            // Cancellation must not be caught by the 'safe' RSS wrapper and reported as a degraded
            // service — it should propagate so the request short-circuits cleanly. See issue #55.
            var sut = BuildSut(
                blobMixes: new[] { MakeMix("1", "https://sc.test/mix-1") },
                rssException: new OperationCanceledException());

            Assert.That(
                async () => await sut.GetLatestAsync(10, CancellationToken.None),
                Throws.InstanceOf<OperationCanceledException>());
        }

        [Test]
        public async Task GetLatestAsync_increments_rss_failure_counter_on_rss_error()
        {
            long measured = 0;
            using var listener = new System.Diagnostics.Metrics.MeterListener();
            listener.InstrumentPublished = (instrument, l) =>
            {
                if (instrument.Meter.Name == CatalogueMetrics.MeterName
                    && instrument.Name == "catalogue.rss_fetch_failures")
                {
                    l.EnableMeasurementEvents(instrument);
                }
            };
            listener.SetMeasurementEventCallback<long>((_, value, _, _) => Interlocked.Add(ref measured, value));
            listener.Start();

            var sut = BuildSut(
                blobMixes: new[] { MakeMix("1", "https://sc.test/mix-1") },
                rssException: new HttpRequestException("RSS down"));

            await sut.GetLatestAsync(10, CancellationToken.None);

            measured.Should().BeGreaterThanOrEqualTo(1);
        }

        [Test]
        public async Task GetLatestAsync_both_sources_fail_returns_empty()
        {
            var sut = BuildSut(
                blobMixes: Array.Empty<Mix>(),
                rssException: new HttpRequestException("RSS down"));

            var result = await sut.GetLatestAsync(10, CancellationToken.None);

            Assert.That(result, Is.Empty);
        }

        [Test]
        public async Task GetLatestAsync_no_new_discoveries_skips_write()
        {
            var mix = MakeMix("1", "https://sc.test/mix-1");
            var blobRepo = new StubBlobRepository { BlobMixes = new[] { mix } };

            var sut = BuildSut(
                blobRepo: blobRepo,
                blobMixes: new[] { mix },
                rssMixes: new[] { mix });

            await sut.GetLatestAsync(10, CancellationToken.None);

            Assert.That(blobRepo.WriteCallCount, Is.EqualTo(0));
        }

        [Test]
        public async Task GetLatestAsync_normalizes_existing_blob_genres_and_writes_blob()
        {
            var blobMix = MakeMix("1", "https://sc.test/mix-1", genre: "breaks");
            var blobRepo = new StubBlobRepository { BlobMixes = new[] { blobMix } };

            var sut = BuildSut(
                blobRepo: blobRepo,
                blobMixes: new[] { blobMix },
                rssMixes: Array.Empty<Mix>());

            var result = await sut.GetLatestAsync(10, CancellationToken.None);

            Assert.That(result[0].Genre, Is.EqualTo("breakbeat"));
            Assert.That(blobRepo.WriteCallCount, Is.EqualTo(1));
            Assert.That(blobRepo.WrittenMixes![0].Genre, Is.EqualTo("breakbeat"));
        }

        [Test]
        public async Task GetLatestAsync_logs_unknown_genres_once_per_sync()
        {
            var blobMix = MakeMix("1", "https://sc.test/mix-1", genre: "Nu Jazz");
            var rssMix = MakeMix("2", "https://sc.test/mix-2", genre: " nu   jazz ");
            var logger = new ListLogger<BlobBackedMixCatalogueProvider>();

            var sut = BuildSut(
                blobMixes: new[] { blobMix },
                rssMixes: new[] { rssMix },
                logger: logger);

            await sut.GetLatestAsync(10, CancellationToken.None);

            Assert.That(
                logger.Entries.Count(e => e.Level == LogLevel.Warning
                    && e.Message.Contains("Unknown genre value found during catalog sync", StringComparison.Ordinal)
                    && e.Message.Contains("nu jazz", StringComparison.Ordinal)),
                Is.EqualTo(1));
        }

        [Test]
        public async Task GetLatestAsync_updated_rss_description_triggers_write()
        {
            var blobMix = MakeMix("1", "https://sc.test/mix-1", description: "Old tracklist line");
            var rssMix = MakeMix("1", "https://sc.test/mix-1", description: "Fixed tracklist line");
            var blobRepo = new StubBlobRepository { BlobMixes = new[] { blobMix } };

            var sut = BuildSut(
                blobRepo: blobRepo,
                blobMixes: new[] { blobMix },
                rssMixes: new[] { rssMix });

            await sut.GetLatestAsync(10, CancellationToken.None);

            Assert.That(blobRepo.WriteCallCount, Is.EqualTo(1));
        }

        [Test]
        public async Task GetLatestAsync_updated_rss_title_triggers_write()
        {
            var blobMix = MakeMix("1", "https://sc.test/mix-1", title: "Old Title");
            var rssMix = MakeMix("1", "https://sc.test/mix-1", title: "Fixed Title");
            var blobRepo = new StubBlobRepository { BlobMixes = new[] { blobMix } };

            var sut = BuildSut(
                blobRepo: blobRepo,
                blobMixes: new[] { blobMix },
                rssMixes: new[] { rssMix });

            await sut.GetLatestAsync(10, CancellationToken.None);

            Assert.That(blobRepo.WriteCallCount, Is.EqualTo(1));
        }

        [Test]
        public async Task GetLatestAsync_updated_rss_duration_and_image_refreshes_blob_metadata()
        {
            var blobMix = MakeMix(
                "1",
                "https://sc.test/mix-1",
                duration: "00:30:00",
                imageUrl: "https://img.test/old.png");
            var rssMix = MakeMix(
                "1",
                "https://sc.test/mix-1",
                duration: "00:34:55",
                imageUrl: "https://img.test/new.png");
            var blobRepo = new StubBlobRepository { BlobMixes = new[] { blobMix } };

            var sut = BuildSut(
                blobRepo: blobRepo,
                blobMixes: new[] { blobMix },
                rssMixes: new[] { rssMix });

            var result = await sut.GetLatestAsync(10, CancellationToken.None);

            Assert.That(result[0].Duration, Is.EqualTo("00:34:55"));
            Assert.That(result[0].ImageUrl, Is.EqualTo("https://img.test/new.png"));
            Assert.That(blobRepo.WriteCallCount, Is.EqualTo(1));
            Assert.That(blobRepo.WrittenMixes![0].Duration, Is.EqualTo("00:34:55"));
            Assert.That(blobRepo.WrittenMixes![0].ImageUrl, Is.EqualTo("https://img.test/new.png"));
        }

        [Test]
        public async Task GetLatestAsync_metadata_only_rss_refreshes_existing_blob_mix_without_adding_new_discoveries()
        {
            var blobMix = MakeMix("1", "https://sc.test/legacy-mix", "Legacy Mix");
            var existingRssMix = MakeMetadataOnlyMix(
                "tag:soundcloud,2010:tracks/1",
                "https://sc.test/legacy-mix",
                "Legacy Mix",
                "https://img.test/legacy.png");
            var newMetadataOnlyRssMix = MakeMetadataOnlyMix(
                "tag:soundcloud,2010:tracks/2",
                "https://sc.test/new-legacy-mix",
                "New Legacy Mix",
                "https://img.test/new-legacy.png");
            var blobRepo = new StubBlobRepository { BlobMixes = new[] { blobMix } };

            var sut = BuildSut(
                blobRepo: blobRepo,
                blobMixes: new[] { blobMix },
                rssMixes: new[] { existingRssMix, newMetadataOnlyRssMix });

            var result = await sut.GetLatestAsync(10, CancellationToken.None);

            Assert.That(result, Has.Count.EqualTo(1));
            Assert.That(result[0].ImageUrl, Is.EqualTo("https://img.test/legacy.png"));
            Assert.That(result[0].Genre, Is.EqualTo("dnb"));
            Assert.That(result[0].Energy, Is.EqualTo("peak"));
            Assert.That(blobRepo.WriteCallCount, Is.EqualTo(1));
            Assert.That(blobRepo.WrittenMixes, Has.Count.EqualTo(1));
        }

        [Test]
        public async Task GetLatestAsync_caches_result_on_second_call()
        {
            var mix = MakeMix("1", "https://sc.test/mix-1");
            var blobRepo = new StubBlobRepository { BlobMixes = new[] { mix } };

            var sut = BuildSut(
                blobRepo: blobRepo,
                blobMixes: new[] { mix },
                rssMixes: Array.Empty<Mix>());

            await sut.GetLatestAsync(10, CancellationToken.None);
            await sut.GetLatestAsync(10, CancellationToken.None);

            Assert.That(blobRepo.ReadCallCount, Is.EqualTo(1));
        }

        [Test]
        public async Task GetLatestAsync_caps_result_to_maxItems()
        {
            var blobMixes = new[]
            {
                MakeMix("1", "https://sc.test/mix-1"),
                MakeMix("2", "https://sc.test/mix-2"),
                MakeMix("3", "https://sc.test/mix-3"),
            };

            var sut = BuildSut(blobMixes: blobMixes, rssMixes: Array.Empty<Mix>());

            var result = await sut.GetLatestAsync(maxItems: 2, CancellationToken.None);

            Assert.That(result, Has.Count.EqualTo(2));
        }

        [Test]
        public async Task GetLatestAsync_new_rss_mix_prepended_to_front()
        {
            var blobMix = MakeMix("1", "https://sc.test/mix-1", "Blob Mix");
            var newRssMix = MakeMix("2", "https://sc.test/mix-2", "New RSS Mix");

            var sut = BuildSut(
                blobMixes: new[] { blobMix },
                rssMixes: new[] { newRssMix });

            var result = await sut.GetLatestAsync(10, CancellationToken.None);

            Assert.That(result, Has.Count.EqualTo(2));
            Assert.That(result[0].Title, Is.EqualTo("New RSS Mix"));
            Assert.That(result[1].Title, Is.EqualTo("Blob Mix"));
        }

        [Test]
        public async Task GetLatestAsync_description_changed_with_schema_syncs_schema_fields_from_rss()
        {
            var blobMix = MakeMix("1", "https://sc.test/mix-1", description: "old desc", genre: "dnb");
            var rssMix = MakeMix("1", "https://sc.test/mix-1", description: "new desc", genre: "hip-hop");
            var blobRepo = new StubBlobRepository { BlobMixes = new[] { blobMix } };

            var sut = BuildSut(
                blobRepo: blobRepo,
                blobMixes: new[] { blobMix },
                rssMixes: new[] { rssMix });

            var result = await sut.GetLatestAsync(10, CancellationToken.None);

            Assert.That(result[0].Genre, Is.EqualTo("hip-hop"));
            Assert.That(blobRepo.WrittenMixes![0].Genre, Is.EqualTo("hip-hop"));
        }

        [Test]
        public async Task GetLatestAsync_description_unchanged_preserves_blob_schema()
        {
            const string sharedDescription = "same desc";
            var blobMix = MakeMix("1", "https://sc.test/mix-1", description: sharedDescription, genre: "dnb");
            var rssMix = MakeMix("1", "https://sc.test/mix-1", description: sharedDescription, genre: "house");

            var sut = BuildSut(
                blobMixes: new[] { blobMix },
                rssMixes: new[] { rssMix });

            var result = await sut.GetLatestAsync(10, CancellationToken.None);

            Assert.That(result[0].Genre, Is.EqualTo("dnb"));
        }
    }
}
