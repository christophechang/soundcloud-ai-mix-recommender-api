using System;
using System.Linq;
using Changsta.Ai.Core.Domain;
using Changsta.Ai.Infrastructure.Services.Ai.Recommenders;
using NUnit.Framework;

namespace Changsta.Ai.Tests.Unit.Recommenders
{
    public sealed partial class OpenAiMixRecommenderValidationTests
    {
        [Test]
        public void ParseAndValidate_RealHyphenatedEnergyAnchor_IsAccepted()
        {
            var catalogue = new[]
            {
                new Mix
                {
                    Id = "mix-9",
                    Title = "Mid High Mix",
                    Url = "https://soundcloud.com/test/mid-high",
                    Genre = "dnb",
                    Energy = "mid-high",
                    Tracklist = Array.Empty<Track>(),
                },
            };

            const string json = """
                {
                  "results": [{
                    "mixId": "mix-9",
                    "reason": "Sits at mid-high energy.",
                    "why": ["\"mid-high\""],
                    "confidence": 0.8
                  }],
                  "clarifyingQuestion": null
                }
                """;

            AiRecommendationResponse response =
                AiRecommendationResponseValidator.ParseAndValidate(json, catalogue, maxResults: 3);

            Assert.That(response.Results[0].Why, Is.EqualTo(new[] { "\"mid-high\"" }));
        }

        [Test]
        public void ParseAndValidate_CompoundEnergyAnchor_ThrowsWhenStrict()
        {
            // Reproduces issue #121 — the AI emitted "mid-high" for a mix whose energy is "peak".
            const string json = """
                {
                  "results": [{
                    "mixId": "mix-1",
                    "reason": "Great dnb mix.",
                    "why": ["\"dnb\"", "\"mid-high\""],
                    "confidence": 0.9
                  }],
                  "clarifyingQuestion": null
                }
                """;

            Assert.Throws<InvalidOperationException>(() =>
                AiRecommendationResponseValidator.ParseAndValidate(json, DefaultCatalogue, maxResults: 3));
        }

        [Test]
        public void ParseAndValidate_DropUnverifiableAnchors_KeepsResultWithoutTheBadAnchor()
        {
            const string json = """
                {
                  "results": [{
                    "mixId": "mix-1",
                    "reason": "Great dnb mix.",
                    "why": ["\"dnb\"", "\"mid-high\""],
                    "confidence": 0.9
                  }],
                  "clarifyingQuestion": null
                }
                """;

            AiRecommendationResponse response = AiRecommendationResponseValidator.ParseAndValidate(
                json, DefaultCatalogue, maxResults: 3, dropUnverifiableAnchors: true);

            Assert.That(response.Results, Has.Count.EqualTo(1));
            Assert.That(response.Results[0].Why, Is.EqualTo(new[] { "\"dnb\"" }));
        }

        [Test]
        public void ParseAndValidate_DropUnverifiableAnchors_DropsResultWithNoSurvivingAnchor()
        {
            const string json = """
                {
                  "results": [{
                    "mixId": "mix-1",
                    "reason": "Great dnb mix.",
                    "why": ["\"mid-high\""],
                    "confidence": 0.9
                  }],
                  "clarifyingQuestion": null
                }
                """;

            AiRecommendationResponse response = AiRecommendationResponseValidator.ParseAndValidate(
                json, DefaultCatalogue, maxResults: 3, dropUnverifiableAnchors: true);

            Assert.That(response.Results, Is.Empty);
        }

        [Test]
        public void ParseAndValidate_DropUnverifiableAnchors_KeepsOtherResultsWhenOneIsDropped()
        {
            var catalogue = new[]
            {
                DefaultMix,
                new Mix
                {
                    Id = "mix-2",
                    Title = "Second Mix",
                    Url = "https://soundcloud.com/test/second",
                    Genre = "dnb",
                    Energy = "peak",
                    Tracklist = Array.Empty<Track>(),
                },
            };

            const string json = """
                {
                  "results": [
                    {
                      "mixId": "mix-1",
                      "reason": "Only an invented anchor.",
                      "why": ["\"mid-high\""],
                      "confidence": 0.9
                    },
                    {
                      "mixId": "mix-2",
                      "reason": "Solid dnb.",
                      "why": ["\"dnb\""],
                      "confidence": 0.8
                    }
                  ],
                  "clarifyingQuestion": null
                }
                """;

            AiRecommendationResponse response = AiRecommendationResponseValidator.ParseAndValidate(
                json, catalogue, maxResults: 3, dropUnverifiableAnchors: true);

            Assert.That(response.Results.Select(r => r.MixId), Is.EqualTo(new[] { "mix-2" }));
        }

        [Test]
        public void ParseAndValidate_DropUnverifiableAnchors_StillRejectsUnknownMixId()
        {
            const string json = """
                {
                  "results": [{
                    "mixId": "not-in-catalogue",
                    "reason": "Great dnb mix.",
                    "why": ["\"dnb\""],
                    "confidence": 0.9
                  }],
                  "clarifyingQuestion": null
                }
                """;

            Assert.Throws<InvalidOperationException>(() =>
                AiRecommendationResponseValidator.ParseAndValidate(
                    json, DefaultCatalogue, maxResults: 3, dropUnverifiableAnchors: true));
        }

        [Test]
        public void ParseAndValidate_DropUnverifiableAnchors_NeverRewritesAnAnchorToFit()
        {
            // "mid-high" must not be normalised into the mix's real energy value.
            const string json = """
                {
                  "results": [{
                    "mixId": "mix-1",
                    "reason": "Great dnb mix.",
                    "why": ["\"dnb\"", "\"mid-high\""],
                    "confidence": 0.9
                  }],
                  "clarifyingQuestion": null
                }
                """;

            AiRecommendationResponse response = AiRecommendationResponseValidator.ParseAndValidate(
                json, DefaultCatalogue, maxResults: 3, dropUnverifiableAnchors: true);

            Assert.That(response.Results[0].Why, Does.Not.Contain("\"peak\""));
            Assert.That(response.Results[0].Why, Does.Not.Contain("\"mid-high\""));
        }

        [Test]
        public void ParseAndValidate_QueryWordUsedAsAnchorNotInMixMoods_Throws()
        {
            // "driving" comes from a user query like "something driving for a long run"
            // but the mix's moods do not include "driving" — the AI must not copy query words as anchors
            var catalogueWithoutDriving = new[]
            {
                new Mix
                {
                    Id = "mix-1",
                    Title = "Test Mix",
                    Url = "https://soundcloud.com/test/mix",
                    Description = "Energetic dnb set.",
                    Genre = "dnb",
                    Energy = "peak",
                    BpmMin = 172,
                    BpmMax = 174,
                    Moods = new[] { "dark", "rolling" },
                    Tracklist = new[] { new Track { Artist = "Calibre", Title = "Pillow Dub" } },
                },
            };

            const string json = """
                {
                  "results": [{
                    "mixId": "mix-1",
                    "reason": "High-energy dnb for a long run.",
                    "why": ["\"driving\""],
                    "confidence": 0.8
                  }],
                  "clarifyingQuestion": null
                }
                """;

            Assert.Throws<InvalidOperationException>(() =>
                AiRecommendationResponseValidator.ParseAndValidate(json, catalogueWithoutDriving, maxResults: 3));
        }
    }
}
