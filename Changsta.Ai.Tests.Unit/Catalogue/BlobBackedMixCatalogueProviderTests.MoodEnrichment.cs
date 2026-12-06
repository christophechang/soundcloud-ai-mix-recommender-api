using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Changsta.Ai.Core.Domain;
using Changsta.Ai.Infrastructure.Services.Azure.Catalogue;
using Microsoft.Extensions.Logging;
using NUnit.Framework;

namespace Changsta.Ai.Tests.Unit.Catalogue
{
    public sealed partial class BlobBackedMixCatalogueProviderTests
    {
        [Test]
        public async Task GetLatestAsync_calls_enricher_when_catalog_has_unknown_moods()
        {
            var rssMix = MakeMix("1", "https://sc.test/mix-1", moods: new[] { "melancholic" });
            var enricher = new StubMoodWeightEnricher();
            var enrichmentRepo = new StubMoodWeightEnrichmentRepository();

            var sut = BuildSut(
                blobMixes: Array.Empty<Mix>(),
                rssMixes: new[] { rssMix },
                enrichmentRepo: enrichmentRepo,
                enricher: enricher);

            await sut.GetLatestAsync(10, CancellationToken.None);

            Assert.That(enricher.CallCount, Is.EqualTo(1));
            Assert.That(enricher.ReceivedNewMoods, Contains.Item("melancholic"));
        }

        [Test]
        public async Task GetLatestAsync_skips_enricher_when_all_moods_are_known()
        {
            var baseWeights = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase) { ["warm"] = 2.0 };
            var rssMix = MakeMix("1", "https://sc.test/mix-1", moods: new[] { "warm" });
            var enricher = new StubMoodWeightEnricher();

            var sut = BuildSut(
                blobMixes: Array.Empty<Mix>(),
                rssMixes: new[] { rssMix },
                moodWeights: baseWeights,
                enricher: enricher);

            await sut.GetLatestAsync(10, CancellationToken.None);

            Assert.That(enricher.CallCount, Is.EqualTo(0));
        }

        [Test]
        public async Task GetLatestAsync_skips_enricher_when_catalog_has_no_moods()
        {
            var rssMix = MakeMix("1", "https://sc.test/mix-1");
            var enricher = new StubMoodWeightEnricher();

            var sut = BuildSut(
                blobMixes: Array.Empty<Mix>(),
                rssMixes: new[] { rssMix },
                enricher: enricher);

            await sut.GetLatestAsync(10, CancellationToken.None);

            Assert.That(enricher.CallCount, Is.EqualTo(0));
        }

        [Test]
        public async Task GetLatestAsync_passes_all_effective_weights_to_enricher_as_context()
        {
            var baseWeights = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase) { ["warm"] = 2.0 };
            var storedEnriched = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase) { ["funky"] = 1.5 };
            var rssMix = MakeMix("1", "https://sc.test/mix-1", moods: new[] { "melancholic" });

            var enricher = new StubMoodWeightEnricher();
            var enrichmentRepo = new StubMoodWeightEnrichmentRepository { StoredWeights = storedEnriched };

            var sut = BuildSut(
                blobMixes: Array.Empty<Mix>(),
                rssMixes: new[] { rssMix },
                moodWeights: baseWeights,
                enrichmentRepo: enrichmentRepo,
                enricher: enricher);

            await sut.GetLatestAsync(10, CancellationToken.None);

            Assert.That(enricher.ReceivedExistingWeights, Contains.Key("warm"));
            Assert.That(enricher.ReceivedExistingWeights, Contains.Key("funky"));
        }

        [Test]
        public async Task GetLatestAsync_writes_sidecar_after_enricher_returns_new_scores()
        {
            var rssMix = MakeMix("1", "https://sc.test/mix-1", moods: new[] { "melancholic" });
            var enricher = new StubMoodWeightEnricher
            {
                ReturnValue = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase)
                    { ["melancholic"] = -0.5 },
            };
            var enrichmentRepo = new StubMoodWeightEnrichmentRepository();

            var sut = BuildSut(
                blobMixes: Array.Empty<Mix>(),
                rssMixes: new[] { rssMix },
                enrichmentRepo: enrichmentRepo,
                enricher: enricher);

            await sut.GetLatestAsync(10, CancellationToken.None);

            Assert.That(enrichmentRepo.WriteCallCount, Is.EqualTo(1));
            Assert.That(enrichmentRepo.WrittenWeights, Contains.Key("melancholic"));
        }

        [Test]
        public async Task GetLatestAsync_sidecar_write_failure_still_returns_catalog()
        {
            var rssMix = MakeMix("1", "https://sc.test/mix-1", moods: new[] { "melancholic" });
            var enricher = new StubMoodWeightEnricher
            {
                ReturnValue = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase)
                    { ["melancholic"] = -0.5 },
            };
            var enrichmentRepo = new StubMoodWeightEnrichmentRepository
            {
                WriteException = new InvalidOperationException("sidecar unavailable"),
            };
            var logger = new ListLogger<BlobBackedMixCatalogueProvider>();

            var sut = BuildSut(
                blobMixes: Array.Empty<Mix>(),
                rssMixes: new[] { rssMix },
                enrichmentRepo: enrichmentRepo,
                enricher: enricher,
                logger: logger);

            var result = await sut.GetLatestAsync(10, CancellationToken.None);

            Assert.That(result, Has.Count.EqualTo(1));
            Assert.That(enrichmentRepo.WriteCallCount, Is.EqualTo(1));
            Assert.That(
                logger.Entries.Any(e => e.Level == LogLevel.Warning
                    && e.Message.Contains("Failed to persist enriched mood weights", StringComparison.Ordinal)),
                Is.True);
        }

        [Test]
        public async Task GetLatestAsync_skips_sidecar_write_when_enricher_returns_empty()
        {
            var rssMix = MakeMix("1", "https://sc.test/mix-1", moods: new[] { "melancholic" });
            var enricher = new StubMoodWeightEnricher();
            var enrichmentRepo = new StubMoodWeightEnrichmentRepository();

            var sut = BuildSut(
                blobMixes: Array.Empty<Mix>(),
                rssMixes: new[] { rssMix },
                enrichmentRepo: enrichmentRepo,
                enricher: enricher);

            await sut.GetLatestAsync(10, CancellationToken.None);

            Assert.That(enrichmentRepo.WriteCallCount, Is.EqualTo(0));
        }

        [Test]
        public async Task GetLatestAsync_merges_sidecar_weights_with_enriched_scores_before_writing()
        {
            var storedEnriched = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase) { ["funky"] = 1.5 };
            var rssMix = MakeMix("1", "https://sc.test/mix-1", moods: new[] { "melancholic" });
            var enricher = new StubMoodWeightEnricher
            {
                ReturnValue = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase)
                    { ["melancholic"] = -0.5 },
            };
            var enrichmentRepo = new StubMoodWeightEnrichmentRepository { StoredWeights = storedEnriched };

            var sut = BuildSut(
                blobMixes: Array.Empty<Mix>(),
                rssMixes: new[] { rssMix },
                enrichmentRepo: enrichmentRepo,
                enricher: enricher);

            await sut.GetLatestAsync(10, CancellationToken.None);

            Assert.That(enrichmentRepo.WrittenWeights, Contains.Key("funky"));
            Assert.That(enrichmentRepo.WrittenWeights, Contains.Key("melancholic"));
        }

        [Test]
        public async Task GetLatestAsync_unknown_moods_deduped_before_sending_to_enricher()
        {
            var mix1 = MakeMix("1", "https://sc.test/mix-1", moods: new[] { "melancholic" });
            var mix2 = MakeMix("2", "https://sc.test/mix-2", moods: new[] { "Melancholic" });
            var enricher = new StubMoodWeightEnricher();
            var enrichmentRepo = new StubMoodWeightEnrichmentRepository();

            var sut = BuildSut(
                blobMixes: Array.Empty<Mix>(),
                rssMixes: new[] { mix1, mix2 },
                enrichmentRepo: enrichmentRepo,
                enricher: enricher);

            await sut.GetLatestAsync(10, CancellationToken.None);

            Assert.That(enricher.ReceivedNewMoods, Has.Count.EqualTo(1));
        }

        [Test]
        public async Task GetLatestAsync_no_enricher_configured_runs_without_exception()
        {
            var rssMix = MakeMix("1", "https://sc.test/mix-1", moods: new[] { "melancholic" });

            var sut = BuildSut(
                blobMixes: Array.Empty<Mix>(),
                rssMixes: new[] { rssMix });

            var result = await sut.GetLatestAsync(10, CancellationToken.None);

            Assert.That(result, Has.Count.EqualTo(1));
        }
    }
}
