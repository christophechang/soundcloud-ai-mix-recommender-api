using Changsta.Ai.Core.Domain;
using Changsta.Ai.Infrastructure.Services.Ai.Recommenders;
using NUnit.Framework;

namespace Changsta.Ai.Tests.Unit.Recommenders
{
    public sealed partial class OpenAiMixRecommenderValidationTests
    {
        [Test]
        public void IsTrackSpecificQuery_ExplicitTrackLanguage_ReturnsTrue()
        {
            bool result = MixRecommendationQueryAnalyzer.IsTrackSpecificQuery("find mixes with the track Pillow Dub");

            Assert.That(result, Is.True);
        }

        [Test]
        public void IsTrackSpecificQuery_ArtistRequest_ReturnsFalse()
        {
            bool result = MixRecommendationQueryAnalyzer.IsTrackSpecificQuery("find mixes with Calibre");

            Assert.That(result, Is.False);
        }

        [Test]
        public void TryExtractBpmFromMixedQuery_ValidMixedQuery_ReturnsTrue()
        {
            bool result = MixRecommendationQueryAnalyzer.TryExtractBpmFromMixedQuery("dark dnb around 174bpm", out int bpm);

            Assert.That(result, Is.True);
            Assert.That(bpm, Is.EqualTo(174));
        }

        [Test]
        public void TryExtractBpmFromMixedQuery_OverMaxQuestionLength_ReturnsFalse()
        {
            string query = new string('a', 501) + " 174 bpm";

            bool result = MixRecommendationQueryAnalyzer.TryExtractBpmFromMixedQuery(query, out int bpm);

            Assert.That(result, Is.False);
            Assert.That(bpm, Is.EqualTo(0));
        }

        [TestCase("130", true, 130)]
        [TestCase("174", true, 174)]
        [TestCase("100", true, 100)]
        [TestCase("200", true, 200)]
        [TestCase("130bpm", true, 130)]
        [TestCase("130BPM", true, 130)]
        [TestCase("130 bpm", true, 130)]
        [TestCase("59", false, 0)]
        [TestCase("300", false, 0)]
        [TestCase("dnb", false, 0)]
        [TestCase("ukg", false, 0)]
        [TestCase("", false, 0)]
        public void TryParseBpmQuery_VariousInputs_ReturnsExpected(string question, bool expectMatch, int expectedBpm)
        {
            bool result = MixRecommendationQueryAnalyzer.TryParseBpmQuery(question, out int bpm);

            Assert.That(result, Is.EqualTo(expectMatch));
            Assert.That(bpm, Is.EqualTo(expectedBpm));
        }

        [Test]
        public void FilterByBpm_TargetWithinRange_ReturnsMix()
        {
            var mixes = new[]
            {
                new Mix
                {
                    Id = "m1",
                    Title = "House Mix",
                    Url = "https://soundcloud.com/test/house",
                    Genre = "house",
                    Energy = "journey",
                    BpmMin = 120,
                    BpmMax = 126,
                },
            };

            var result = MixRecommendationQueryAnalyzer.FilterByBpm(mixes, 125);

            Assert.That(result, Has.Length.EqualTo(1));
        }

        [Test]
        public void FilterByBpm_TargetOutsideToleranceRange_ExcludesMix()
        {
            var mixes = new[]
            {
                new Mix
                {
                    Id = "m1",
                    Title = "DnB Mix",
                    Url = "https://soundcloud.com/test/dnb",
                    Genre = "dnb",
                    Energy = "peak",
                    BpmMin = 172,
                    BpmMax = 174,
                },
            };

            var result = MixRecommendationQueryAnalyzer.FilterByBpm(mixes, 130);

            Assert.That(result, Is.Empty);
        }

        [Test]
        public void FilterByBpm_TargetAtToleranceBoundary_IncludesMix()
        {
            var mixes = new[]
            {
                new Mix
                {
                    Id = "m1",
                    Title = "Bass Mix",
                    Url = "https://soundcloud.com/test/bass",
                    Genre = "ukbass",
                    Energy = "mid",
                    BpmMin = 140,
                    BpmMax = 145,
                },
            };

            // target 130 is exactly 10 below lo=140, so within tolerance
            var result = MixRecommendationQueryAnalyzer.FilterByBpm(mixes, 130);

            Assert.That(result, Has.Length.EqualTo(1));
        }

        [Test]
        public void FilterByBpm_MixWithNoBpm_IsExcluded()
        {
            var mixes = new[]
            {
                new Mix
                {
                    Id = "m1",
                    Title = "Unknown BPM Mix",
                    Url = "https://soundcloud.com/test/unknown",
                    Genre = "house",
                    Energy = "journey",
                },
            };

            var result = MixRecommendationQueryAnalyzer.FilterByBpm(mixes, 130);

            Assert.That(result, Is.Empty);
        }

        [TestCase("dark dnb around 130bpm", true, 130)]
        [TestCase("dark dnb 130bpm", true, 130)]
        [TestCase("something at 174 bpm", true, 174)]
        [TestCase("ukg at 132", true, 132)]
        [TestCase("about 170 journey", true, 170)]
        [TestCase("~130 vibes", true, 130)]
        [TestCase("@174", true, 174)]
        [TestCase("dnb mixes 172bpm", true, 172)]
        [TestCase("dark dnb mixes", false, 0)]
        [TestCase("dnb", false, 0)]
        [TestCase("top 130 tracks", false, 0)]
        public void TryExtractBpmFromMixedQuery_VariousInputs_ReturnsExpected(string question, bool expectMatch, int expectedBpm)
        {
            bool result = MixRecommendationQueryAnalyzer.TryExtractBpmFromMixedQuery(question, out int bpm);

            Assert.That(result, Is.EqualTo(expectMatch));
            Assert.That(bpm, Is.EqualTo(expectedBpm));
        }

        [TestCase("dnb", true, "dnb")]
        [TestCase("DNB", true, "dnb")]
        [TestCase("dnb mixes", true, "dnb")]
        [TestCase("d&b", true, "dnb")]
        [TestCase("drum and bass", true, "dnb")]
        [TestCase("drum & bass", true, "dnb")]
        [TestCase("liquid drum and bass", true, "dnb")]
        [TestCase("neurofunk", true, "dnb")]
        [TestCase("dark dnb with Calibre", true, "dnb")]
        [TestCase("house", true, "house")]
        [TestCase("house music", true, "house")]
        [TestCase("tech house", true, "techno")]
        [TestCase("tech-house", true, "techno")]
        [TestCase("deep house", true, "deep-house")]
        [TestCase("deep-house", true, "deep-house")]
        [TestCase("ukg", true, "ukg")]
        [TestCase("uk garage", true, "ukg")]
        [TestCase("garage", true, "ukg")]
        [TestCase("two step", true, "ukg")]
        [TestCase("2-step", true, "ukg")]
        [TestCase("2step", true, "ukg")]
        [TestCase("uk-bass", true, "uk bass")]
        [TestCase("uk bass", true, "uk bass")]
        [TestCase("hip-hop", true, "hip-hop")]
        [TestCase("hip hop", true, "hip-hop")]
        [TestCase("hiphop", true, "hip-hop")]
        [TestCase("jungle", true, "jungle")]
        [TestCase("ragga jungle", true, "jungle")]
        [TestCase("techno", true, "techno")]
        [TestCase("breaks", true, "breakbeat")]
        [TestCase("breakbeat", true, "breakbeat")]
        [TestCase("break beat", true, "breakbeat")]
        [TestCase("electronica", true, "electronica")]
        [TestCase("idm", true, "electronica")]
        [TestCase("something dark and heavy", false, null)]
        [TestCase("Calibre mixes", false, null)]
        [TestCase("174bpm", false, null)]
        [TestCase("", false, null)]
        public void TryExtractGenreFilter_VariousInputs_ReturnsExpected(string question, bool expectMatch, string? expectedGenre)
        {
            bool result = MixRecommendationQueryAnalyzer.TryExtractGenreFilter(question, out string? genre);

            Assert.That(result, Is.EqualTo(expectMatch));
            Assert.That(genre, Is.EqualTo(expectedGenre));
        }

        [Test]
        public void FilterByGenre_MatchingGenre_ReturnsMix()
        {
            var mixes = new[]
            {
                new Mix
                {
                    Id = "m1",
                    Title = "DnB Mix",
                    Url = "https://soundcloud.com/test/dnb",
                    Genre = "dnb",
                    Energy = "peak",
                },
                new Mix
                {
                    Id = "m2",
                    Title = "House Mix",
                    Url = "https://soundcloud.com/test/house",
                    Genre = "house",
                    Energy = "journey",
                },
            };

            var result = MixRecommendationQueryAnalyzer.FilterByGenre(mixes, "dnb");

            Assert.That(result, Has.Length.EqualTo(1));
            Assert.That(result[0].Id, Is.EqualTo("m1"));
        }

        [Test]
        public void FilterByGenre_CaseInsensitive_ReturnsMix()
        {
            var mixes = new[]
            {
                new Mix
                {
                    Id = "m1",
                    Title = "DnB Mix",
                    Url = "https://soundcloud.com/test/dnb",
                    Genre = "DNB",
                    Energy = "peak",
                },
            };

            var result = MixRecommendationQueryAnalyzer.FilterByGenre(mixes, "dnb");

            Assert.That(result, Has.Length.EqualTo(1));
        }

        [Test]
        public void FilterByGenre_NoMatchingGenre_ReturnsEmpty()
        {
            var mixes = new[]
            {
                new Mix
                {
                    Id = "m1",
                    Title = "House Mix",
                    Url = "https://soundcloud.com/test/house",
                    Genre = "house",
                    Energy = "journey",
                },
            };

            var result = MixRecommendationQueryAnalyzer.FilterByGenre(mixes, "dnb");

            Assert.That(result, Is.Empty);
        }

        [Test]
        public void TryExtractGenreFilter_DeepHousePrecedesHouse()
        {
            bool result = MixRecommendationQueryAnalyzer.TryExtractGenreFilter("deep house vibes", out string? genre);

            Assert.That(result, Is.True);
            Assert.That(genre, Is.EqualTo("deep-house"));
        }

        [Test]
        public void TryExtractGenreFilter_ThreeArgOverload_ReturnsMatchedAlias()
        {
            bool result = MixRecommendationQueryAnalyzer.TryExtractGenreFilter("drum and bass mixes", out string? genre, out string? matchedAlias);

            Assert.That(result, Is.True);
            Assert.That(genre, Is.EqualTo("dnb"));
            Assert.That(matchedAlias, Is.EqualTo("drum and bass"));
        }

        [TestCase("dnb", "dnb", true)]
        [TestCase("DNB mixes", "dnb", true)]
        [TestCase("show me some dnb", "dnb", true)]
        [TestCase("give me all the dnb", "dnb", true)]
        [TestCase("dnb please", "dnb", true)]
        [TestCase("drum and bass", "drum and bass", true)]
        [TestCase("house music", "house", true)]
        [TestCase("dark dnb with Calibre", "dnb", false)]
        [TestCase("dark dnb", "dnb", false)]
        [TestCase("dnb at 174bpm", "dnb", false)]
        [TestCase("rolling dnb", "dnb", false)]
        public void IsPureGenreQuery_VariousInputs_ReturnsExpected(string question, string matchedAlias, bool expectedPure)
        {
            bool result = MixRecommendationQueryAnalyzer.IsPureGenreQuery(question, matchedAlias);

            Assert.That(result, Is.EqualTo(expectedPure));
        }
    }
}
