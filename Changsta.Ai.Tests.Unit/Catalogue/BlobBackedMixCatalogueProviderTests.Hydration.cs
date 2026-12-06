using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Changsta.Ai.Core.Domain;
using NUnit.Framework;

namespace Changsta.Ai.Tests.Unit.Catalogue
{
    public sealed partial class BlobBackedMixCatalogueProviderTests
    {
        [Test]
        public async Task GetLatestAsync_blob_mix_with_intro_bearing_description_hydrates_intro_and_writes_blob()
        {
            const string description =
                "Dark UK Bass session.\n" +
                "\n" +
                "Tracklist\n" +
                "Artist A - Track One\n";

            var blobMix = MakeMix("1", "https://sc.test/mix-1", description: description);
            var blobRepo = new StubBlobRepository { BlobMixes = new[] { blobMix } };

            var sut = BuildSut(
                blobRepo: blobRepo,
                blobMixes: new[] { blobMix },
                rssMixes: Array.Empty<Mix>());

            var result = await sut.GetLatestAsync(10, CancellationToken.None);

            Assert.That(result[0].Intro, Is.EqualTo("Dark UK Bass session."));
            Assert.That(blobRepo.WriteCallCount, Is.EqualTo(1));
            Assert.That(blobRepo.WrittenMixes![0].Intro, Is.EqualTo("Dark UK Bass session."));
        }

        [Test]
        public async Task GetLatestAsync_blob_mix_with_intro_already_set_skips_hydration_and_skips_write()
        {
            const string description =
                "Dark UK Bass session.\n" +
                "\n" +
                "Tracklist\n" +
                "Artist A - Track One\n";

            var blobMix = new Mix
            {
                Id = "1",
                Title = "Test Mix",
                Url = "https://sc.test/mix-1",
                Genre = "dnb",
                Energy = "peak",
                Description = description,
                Intro = "Dark UK Bass session.",
            };

            var blobRepo = new StubBlobRepository { BlobMixes = new[] { blobMix } };

            var sut = BuildSut(
                blobRepo: blobRepo,
                blobMixes: new[] { blobMix },
                rssMixes: Array.Empty<Mix>());

            await sut.GetLatestAsync(10, CancellationToken.None);

            Assert.That(blobRepo.WriteCallCount, Is.EqualTo(0));
        }

        [Test]
        public async Task GetLatestAsync_description_changed_without_schema_preserves_blob_schema()
        {
            var blobMix = MakeMix("1", "https://sc.test/mix-1", description: "old desc", genre: "dnb");

            // RSS mix has no schema (empty genre) — simulates a legacy/metadata-only item
            var rssMix = new Mix
            {
                Id = "1",
                Title = "Test Mix",
                Url = "https://sc.test/mix-1",
                Description = "new desc without schema",
                Genre = string.Empty,
                Energy = string.Empty,
            };

            var sut = BuildSut(
                blobMixes: new[] { blobMix },
                rssMixes: new[] { rssMix });

            var result = await sut.GetLatestAsync(10, CancellationToken.None);

            Assert.That(result[0].Genre, Is.EqualTo("dnb"));
        }

        [Test]
        public async Task GetLatestAsync_related_mixes_computed_and_written_to_blob_on_first_run()
        {
            var mix1 = MakeMix("1", "https://sc.test/mix-1", genre: "dnb");
            var mix2 = MakeMix("2", "https://sc.test/mix-2", genre: "dnb");

            var blobRepo = new StubBlobRepository();

            var sut = BuildSut(
                blobRepo: blobRepo,
                blobMixes: Array.Empty<Mix>(),
                rssMixes: new[] { mix1, mix2 });

            var result = await sut.GetLatestAsync(10, CancellationToken.None);

            Assert.That(result[0].RelatedMixes, Has.Count.EqualTo(1));
            Assert.That(result[0].RelatedMixes[0].Url, Is.EqualTo("https://sc.test/mix-2"));
            Assert.That(blobRepo.WrittenMixes![0].RelatedMixes, Has.Count.EqualTo(1));
        }

        [Test]
        public async Task GetLatestAsync_related_mixes_stable_no_extra_write()
        {
            var ref2 = new RelatedMixRef { Title = "Mix 2", Url = "https://sc.test/mix-2", ArtworkUrl = null };
            var ref1 = new RelatedMixRef { Title = "Mix 1", Url = "https://sc.test/mix-1", ArtworkUrl = null };

            var mix1 = new Mix
            {
                Id = "1",
                Title = "Mix 1",
                Url = "https://sc.test/mix-1",
                Genre = "dnb",
                Energy = "peak",
                RelatedMixes = new[] { ref2 },
            };

            var mix2 = new Mix
            {
                Id = "2",
                Title = "Mix 2",
                Url = "https://sc.test/mix-2",
                Genre = "dnb",
                Energy = "peak",
                RelatedMixes = new[] { ref1 },
            };

            var blobRepo = new StubBlobRepository { BlobMixes = new[] { mix1, mix2 } };

            var sut = BuildSut(
                blobRepo: blobRepo,
                blobMixes: new[] { mix1, mix2 },
                rssMixes: Array.Empty<Mix>());

            await sut.GetLatestAsync(10, CancellationToken.None);

            Assert.That(blobRepo.WriteCallCount, Is.EqualTo(0));
        }

        [Test]
        public async Task GetLatestAsync_related_mixes_recomputed_when_new_mix_added()
        {
            var existingRef = new RelatedMixRef
            {
                Title = "Mix 2",
                Url = "https://sc.test/mix-2",
                ArtworkUrl = null,
            };

            var blobMix1 = new Mix
            {
                Id = "1",
                Title = "Mix 1",
                Url = "https://sc.test/mix-1",
                Genre = "dnb",
                Energy = "peak",
                RelatedMixes = new[] { existingRef },
            };

            var blobMix2 = new Mix
            {
                Id = "2",
                Title = "Mix 2",
                Url = "https://sc.test/mix-2",
                Genre = "dnb",
                Energy = "peak",
                RelatedMixes = Array.Empty<RelatedMixRef>(),
            };

            var newRssMix = MakeMix("3", "https://sc.test/mix-3", genre: "dnb");

            var blobRepo = new StubBlobRepository { BlobMixes = new[] { blobMix1, blobMix2 } };

            var sut = BuildSut(
                blobRepo: blobRepo,
                blobMixes: new[] { blobMix1, blobMix2 },
                rssMixes: new[] { newRssMix });

            var result = await sut.GetLatestAsync(10, CancellationToken.None);

            Assert.That(
                result.Any(m => m.RelatedMixes.Any(r => r.Url == "https://sc.test/mix-3")),
                Is.True);
            Assert.That(blobRepo.WriteCallCount, Is.EqualTo(1));
        }
    }
}
