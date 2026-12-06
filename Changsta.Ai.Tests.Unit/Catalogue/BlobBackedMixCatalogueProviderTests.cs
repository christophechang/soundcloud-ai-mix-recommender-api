using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Changsta.Ai.Core.Contracts.Ai;
using Changsta.Ai.Core.Contracts.Catalogue;
using Changsta.Ai.Core.Domain;
using Changsta.Ai.Infrastructure.Services.Azure.Catalogue;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;

namespace Changsta.Ai.Tests.Unit.Catalogue
{
    [TestFixture]
    public sealed partial class BlobBackedMixCatalogueProviderTests
    {
        private static BlobBackedMixCatalogueProvider BuildSut(
            StubBlobRepository? blobRepo = null,
            IReadOnlyList<Mix>? blobMixes = null,
            IReadOnlyList<Mix>? rssMixes = null,
            Exception? rssException = null,
            ILogger<BlobBackedMixCatalogueProvider>? logger = null,
            IReadOnlyDictionary<string, double>? moodWeights = null,
            IMoodWeightEnrichmentRepository? enrichmentRepo = null,
            IMoodWeightEnricher? enricher = null)
        {
            var repo = blobRepo ?? new StubBlobRepository
            {
                BlobMixes = blobMixes ?? Array.Empty<Mix>(),
            };

            if (blobMixes is not null && blobRepo is null)
            {
                repo.BlobMixes = blobMixes;
            }

            IMixCatalogueProvider rssProvider = rssException is not null
                ? new ThrowingMixCatalogueProvider(rssException)
                : new StubMixCatalogueProvider(rssMixes ?? Array.Empty<Mix>());

            return new BlobBackedMixCatalogueProvider(
                rssProvider,
                repo,
                new MemoryCache(new MemoryCacheOptions()),
                new StubCatalogCacheInvalidator(),
                logger ?? NullLogger<BlobBackedMixCatalogueProvider>.Instance,
                moodWeights ?? new Dictionary<string, double>(),
                enrichmentRepo,
                enricher);
        }

        private static Mix MakeMix(
            string id,
            string url,
            string title = "Test Mix",
            string? description = null,
            string? duration = null,
            string? imageUrl = null,
            string genre = "dnb",
            DateTimeOffset? publishedAt = null,
            IReadOnlyList<Track>? tracklist = null,
            IReadOnlyList<string>? moods = null)
        {
            return new Mix
            {
                Id = id,
                Title = title,
                Url = url,
                Genre = genre,
                Energy = "peak",
                Description = description,
                Duration = duration,
                ImageUrl = imageUrl,
                PublishedAt = publishedAt,
                Tracklist = tracklist ?? Array.Empty<Track>(),
                Moods = moods ?? Array.Empty<string>(),
            };
        }

        private static Mix MakeMetadataOnlyMix(
            string id,
            string url,
            string title,
            string imageUrl)
        {
            return new Mix
            {
                Id = id,
                Title = title,
                Url = url,
                Genre = string.Empty,
                Energy = string.Empty,
                ImageUrl = imageUrl,
            };
        }

        private sealed class StubMixCatalogueProvider : IMixCatalogueProvider
        {
            private readonly IReadOnlyList<Mix> _mixes;

            public StubMixCatalogueProvider(IReadOnlyList<Mix> mixes)
            {
                _mixes = mixes;
            }

            public Task<IReadOnlyList<Mix>> GetLatestAsync(int maxItems, CancellationToken cancellationToken)
            {
                return Task.FromResult(_mixes);
            }
        }

        private sealed class DelayingMixCatalogueProvider : IMixCatalogueProvider
        {
            private readonly IReadOnlyList<Mix> _mixes;
            private readonly TimeSpan _delay;

            public DelayingMixCatalogueProvider(IReadOnlyList<Mix> mixes, TimeSpan delay)
            {
                _mixes = mixes;
                _delay = delay;
            }

            public int CallCount { get; private set; }

            public async Task<IReadOnlyList<Mix>> GetLatestAsync(int maxItems, CancellationToken cancellationToken)
            {
                CallCount++;
                await Task.Delay(_delay, cancellationToken).ConfigureAwait(false);
                return _mixes;
            }
        }

        private sealed class ThrowingMixCatalogueProvider : IMixCatalogueProvider
        {
            private readonly Exception _exception;

            public ThrowingMixCatalogueProvider(Exception exception)
            {
                _exception = exception;
            }

            public Task<IReadOnlyList<Mix>> GetLatestAsync(int maxItems, CancellationToken cancellationToken)
            {
                throw _exception;
            }
        }

        private sealed class StubCatalogCacheInvalidator : ICatalogCacheInvalidator
        {
            public int Version => 0;

            public void Invalidate()
            {
            }
        }

        private sealed class IncrementingCacheInvalidator : ICatalogCacheInvalidator
        {
            public int Version { get; private set; }

            public void Invalidate() => Version++;
        }

        private sealed class StubBlobRepository : IBlobMixCatalogueRepository
        {
            public IReadOnlyList<Mix> BlobMixes { get; set; } = Array.Empty<Mix>();

            public string? ReadETag { get; set; } = "etag-0";

            public IReadOnlyList<Mix>? WrittenMixes { get; private set; }

            public string? WrittenETag { get; private set; }

            public Exception? WriteException { get; set; }

            public int WriteCallCount { get; private set; }

            public int ReadCallCount { get; private set; }

            public Task<CatalogReadResult> ReadAsync(CancellationToken cancellationToken)
            {
                ReadCallCount++;
                return Task.FromResult(new CatalogReadResult(BlobMixes, ReadETag));
            }

            public Task WriteAsync(IReadOnlyList<Mix> mixes, string? expectedETag, CancellationToken cancellationToken)
            {
                WriteCallCount++;
                if (WriteException is not null)
                {
                    throw WriteException;
                }

                WrittenMixes = mixes;
                WrittenETag = expectedETag;
                return Task.CompletedTask;
            }
        }

        private sealed class StubMoodWeightEnricher : IMoodWeightEnricher
        {
            public IReadOnlyList<string>? ReceivedNewMoods { get; private set; }

            public IReadOnlyDictionary<string, double>? ReceivedExistingWeights { get; private set; }

            public int CallCount { get; private set; }

            public IReadOnlyDictionary<string, double> ReturnValue { get; set; } =
                new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);

            public Task<IReadOnlyDictionary<string, double>> EnrichAsync(
                IReadOnlyDictionary<string, double> existingWeights,
                IReadOnlyList<string> newMoods,
                CancellationToken cancellationToken = default)
            {
                CallCount++;
                ReceivedExistingWeights = existingWeights;
                ReceivedNewMoods = newMoods;
                return Task.FromResult(ReturnValue);
            }
        }

        private sealed class StubMoodWeightEnrichmentRepository : IMoodWeightEnrichmentRepository
        {
            public IReadOnlyDictionary<string, double> StoredWeights { get; set; } =
                new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);

            public IReadOnlyDictionary<string, double>? WrittenWeights { get; private set; }

            public Exception? WriteException { get; set; }

            public int WriteCallCount { get; private set; }

            public Task<IReadOnlyDictionary<string, double>> ReadAsync(CancellationToken cancellationToken)
            {
                return Task.FromResult(StoredWeights);
            }

            public Task WriteAsync(IReadOnlyDictionary<string, double> weights, CancellationToken cancellationToken)
            {
                WriteCallCount++;
                if (WriteException is not null)
                {
                    throw WriteException;
                }

                WrittenWeights = weights;
                return Task.CompletedTask;
            }
        }

        private sealed class ListLogger<T> : ILogger<T>
        {
            public List<LogEntry> Entries { get; } = new();

            public IDisposable BeginScope<TState>(TState state)
                where TState : notnull
            {
                return NullScope.Instance;
            }

            public bool IsEnabled(LogLevel logLevel)
            {
                return true;
            }

            public void Log<TState>(
                LogLevel logLevel,
                EventId eventId,
                TState state,
                Exception? exception,
                Func<TState, Exception?, string> formatter)
            {
                Entries.Add(new LogEntry(logLevel, formatter(state, exception)));
            }

            public sealed class LogEntry
            {
                public LogEntry(LogLevel level, string message)
                {
                    Level = level;
                    Message = message;
                }

                public LogLevel Level { get; }

                public string Message { get; }
            }

            private sealed class NullScope : IDisposable
            {
                public static readonly NullScope Instance = new();

                public void Dispose()
                {
                }
            }
        }
    }
}
