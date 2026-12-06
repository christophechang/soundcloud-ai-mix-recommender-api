using System;
using Changsta.Ai.Core.Domain;
using Changsta.Ai.Infrastructure.Services.Ai.Recommenders;
using NUnit.Framework;

namespace Changsta.Ai.Tests.Unit.Recommenders
{
    public sealed partial class OpenAiMixRecommenderValidationTests
    {
        [Test]
        public void ParseAndValidate_ZeroResults_Succeeds()
        {
            const string json = """{ "results": [], "clarifyingQuestion": null }""";

            Assert.DoesNotThrow(() =>
                AiRecommendationResponseValidator.ParseAndValidate(json, DefaultCatalogue, maxResults: 3));
        }

        [Test]
        public void ParseAndValidate_FourWhyItems_Succeeds()
        {
            const string json = """
                {
                  "results": [{
                    "mixId": "mix-1",

                    "reason": "A dark driving dnb mix at peak energy.",
                    "why": ["\"dnb\"", "\"peak\"", "\"driving\"", "\"dark\""],
                    "confidence": 0.9
                  }],
                  "clarifyingQuestion": null
                }
                """;

            Assert.DoesNotThrow(() =>
                AiRecommendationResponseValidator.ParseAndValidate(json, DefaultCatalogue, maxResults: 3));
        }

        [Test]
        public void ParseAndValidate_SingleWhyItem_Succeeds()
        {
            // With why minimum relaxed to 1, a single anchor is valid
            const string json = """
                {
                  "results": [{
                    "mixId": "mix-1",

                    "reason": "Features classic dnb production.",
                    "why": ["\"dnb\""],
                    "confidence": 0.9
                  }],
                  "clarifyingQuestion": null
                }
                """;

            Assert.DoesNotThrow(() =>
                AiRecommendationResponseValidator.ParseAndValidate(json, DefaultCatalogue, maxResults: 3));
        }

        [Test]
        public void ParseAndValidate_UnknownMixId_Throws()
        {
            const string json = """
                {
                  "results": [{
                    "mixId": "does-not-exist",

                    "reason": "Great dnb mix.",
                    "why": ["\"dnb\"", "\"peak\""],
                    "confidence": 0.9
                  }],
                  "clarifyingQuestion": null
                }
                """;

            Assert.Throws<InvalidOperationException>(() =>
                AiRecommendationResponseValidator.ParseAndValidate(json, DefaultCatalogue, maxResults: 3));
        }

        [Test]
        public void ParseAndValidate_TitleInResponse_Throws()
        {
            const string json = """
                {
                  "results": [{
                    "mixId": "mix-1",
                    "title": "Test Mix",
                    "reason": "Great dnb mix.",
                    "why": ["\"dnb\"", "\"peak\""],
                    "confidence": 0.9
                  }],
                  "clarifyingQuestion": null
                }
                """;

            Assert.Throws<InvalidOperationException>(() =>
                AiRecommendationResponseValidator.ParseAndValidate(json, DefaultCatalogue, maxResults: 3));
        }

        [Test]
        public void ParseAndValidate_UrlInResponse_Throws()
        {
            const string json = """
                {
                  "results": [{
                    "mixId": "mix-1",
                    "url": "https://soundcloud.com/test/mix",
                    "reason": "Great dnb mix.",
                    "why": ["\"dnb\"", "\"peak\""],
                    "confidence": 0.9
                  }],
                  "clarifyingQuestion": null
                }
                """;

            Assert.Throws<InvalidOperationException>(() =>
                AiRecommendationResponseValidator.ParseAndValidate(json, DefaultCatalogue, maxResults: 3));
        }

        [Test]
        public void ParseAndValidate_ZeroWhyItems_Throws()
        {
            const string json = """
                {
                  "results": [{
                    "mixId": "mix-1",

                    "reason": "A great dnb mix.",
                    "why": [],
                    "confidence": 0.9
                  }],
                  "clarifyingQuestion": null
                }
                """;

            Assert.Throws<InvalidOperationException>(() =>
                AiRecommendationResponseValidator.ParseAndValidate(json, DefaultCatalogue, maxResults: 3));
        }

        [Test]
        public void ParseAndValidate_TooManyWhyItems_Throws()
        {
            const string json = """
                {
                  "results": [{
                    "mixId": "mix-1",

                    "reason": "Great dnb mix.",
                    "why": ["\"dnb\"", "\"peak\"", "\"driving\"", "\"dark\"", "\"rolling\""],
                    "confidence": 0.9
                  }],
                  "clarifyingQuestion": null
                }
                """;

            Assert.Throws<InvalidOperationException>(() =>
                AiRecommendationResponseValidator.ParseAndValidate(json, DefaultCatalogue, maxResults: 3));
        }

        [Test]
        public void ParseAndValidate_ConfidenceAboveOne_Throws()
        {
            const string json = """
                {
                  "results": [{
                    "mixId": "mix-1",

                    "reason": "Great dnb mix.",
                    "why": ["\"dnb\"", "\"peak\""],
                    "confidence": 1.5
                  }],
                  "clarifyingQuestion": null
                }
                """;

            Assert.Throws<InvalidOperationException>(() =>
                AiRecommendationResponseValidator.ParseAndValidate(json, DefaultCatalogue, maxResults: 3));
        }

        [Test]
        public void ParseAndValidate_ConfidenceBelowZero_Throws()
        {
            const string json = """
                {
                  "results": [{
                    "mixId": "mix-1",

                    "reason": "Great dnb mix.",
                    "why": ["\"dnb\"", "\"peak\""],
                    "confidence": -0.1
                  }],
                  "clarifyingQuestion": null
                }
                """;

            Assert.Throws<InvalidOperationException>(() =>
                AiRecommendationResponseValidator.ParseAndValidate(json, DefaultCatalogue, maxResults: 3));
        }

        [Test]
        public void ParseAndValidate_ExtraTopLevelProperty_Throws()
        {
            const string json = """
                {
                  "results": [],
                  "clarifyingQuestion": null,
                  "extra": "bad"
                }
                """;

            Assert.Throws<InvalidOperationException>(() =>
                AiRecommendationResponseValidator.ParseAndValidate(json, DefaultCatalogue, maxResults: 3));
        }

        [Test]
        public void ParseAndValidate_ExtraResultProperty_Throws()
        {
            const string json = """
                {
                  "results": [{
                    "mixId": "mix-1",

                    "reason": "Great dnb mix.",
                    "why": ["\"dnb\"", "\"peak\""],
                    "confidence": 0.9,
                    "extra": "bad"
                  }],
                  "clarifyingQuestion": null
                }
                """;

            Assert.Throws<InvalidOperationException>(() =>
                AiRecommendationResponseValidator.ParseAndValidate(json, DefaultCatalogue, maxResults: 3));
        }

        [Test]
        public void ParseAndValidate_ClarifyingQuestionNotNull_Throws()
        {
            const string json = """
                {
                  "results": [],
                  "clarifyingQuestion": "What mood are you looking for?"
                }
                """;

            Assert.Throws<InvalidOperationException>(() =>
                AiRecommendationResponseValidator.ParseAndValidate(json, DefaultCatalogue, maxResults: 3));
        }

        [Test]
        public void ParseAndValidate_ResultsExceedMaxResults_Throws()
        {
            var catalogue = new[]
            {
                DefaultMix,
                new Mix
                {
                    Id = "mix-2",
                    Title = "Second Test Mix",
                    Url = "https://soundcloud.com/test/mix-2",
                    Description = "Another rolling dnb session",
                    Genre = "dnb",
                    Energy = "peak",
                    BpmMin = 172,
                    BpmMax = 174,
                    Moods = new[] { "driving", "dark" },
                    Tracklist = new[] { new Track { Artist = "Noisia", Title = "Shellcase" } },
                },
            };

            const string json = """
                {
                  "results": [
                    {
                      "mixId": "mix-1",

                      "reason": "Great dnb mix.",
                      "why": ["\"dnb\"", "\"peak\""],
                      "confidence": 0.9
                    },
                    {
                      "mixId": "mix-2",

                      "reason": "Another great dnb mix.",
                      "why": ["\"dnb\"", "\"peak\""],
                      "confidence": 0.8
                    }
                  ],
                  "clarifyingQuestion": null
                }
                """;

            Assert.Throws<InvalidOperationException>(() =>
                AiRecommendationResponseValidator.ParseAndValidate(json, catalogue, maxResults: 1));
        }

        [Test]
        public void ParseAndValidate_EmptyJson_Throws()
        {
            Assert.Throws<InvalidOperationException>(() =>
                AiRecommendationResponseValidator.ParseAndValidate(string.Empty, DefaultCatalogue, maxResults: 3));
        }

        [Test]
        public void ParseAndValidate_MissingReason_Throws()
        {
            // JSON with no "reason" key at all — deserialization will fail
            const string json = """
                {
                  "results": [{
                    "mixId": "mix-1",

                    "why": ["\"dnb\"", "\"peak\""],
                    "confidence": 0.9
                  }],
                  "clarifyingQuestion": null
                }
                """;

            Assert.Throws<InvalidOperationException>(() =>
                AiRecommendationResponseValidator.ParseAndValidate(json, DefaultCatalogue, maxResults: 3));
        }

        [Test]
        public void ParseAndValidate_EmptyReason_Throws()
        {
            const string json = """
                {
                  "results": [{
                    "mixId": "mix-1",

                    "reason": "",
                    "why": ["\"dnb\"", "\"peak\""],
                    "confidence": 0.9
                  }],
                  "clarifyingQuestion": null
                }
                """;

            Assert.Throws<InvalidOperationException>(() =>
                AiRecommendationResponseValidator.ParseAndValidate(json, DefaultCatalogue, maxResults: 3));
        }

        [Test]
        public void ParseAndValidate_WhitespaceReason_Throws()
        {
            const string json = """
                {
                  "results": [{
                    "mixId": "mix-1",

                    "reason": "   ",
                    "why": ["\"dnb\"", "\"peak\""],
                    "confidence": 0.9
                  }],
                  "clarifyingQuestion": null
                }
                """;

            Assert.Throws<InvalidOperationException>(() =>
                AiRecommendationResponseValidator.ParseAndValidate(json, DefaultCatalogue, maxResults: 3));
        }

        [Test]
        public void ParseAndValidate_ReasonTooLong_Throws()
        {
            string longReason = new string('x', 301);
            string json = $$"""
                {
                  "results": [{
                    "mixId": "mix-1",

                    "reason": "{{longReason}}",
                    "why": ["\"dnb\"", "\"peak\""],
                    "confidence": 0.9
                  }],
                  "clarifyingQuestion": null
                }
                """;

            Assert.Throws<InvalidOperationException>(() =>
                AiRecommendationResponseValidator.ParseAndValidate(json, DefaultCatalogue, maxResults: 3));
        }

        [Test]
        public void ParseAndValidate_ValidReasonAndSingleAnchor_Succeeds()
        {
            const string json = """
                {
                  "results": [{
                    "mixId": "mix-1",

                    "reason": "This rolling dnb mix features Calibre, matching your artist search.",
                    "why": ["\"Calibre - Pillow Dub\""],
                    "confidence": 0.85
                  }],
                  "clarifyingQuestion": null
                }
                """;

            Assert.DoesNotThrow(() =>
                AiRecommendationResponseValidator.ParseAndValidate(json, DefaultCatalogue, maxResults: 3));
        }

        [Test]
        public void ParseAndValidate_DuplicateMixId_KeepsFirstResult()
        {
            const string json = """
                {
                  "results": [
                    {
                      "mixId": "mix-1",

                      "reason": "Great dnb mix.",
                      "why": ["\"dnb\""],
                      "confidence": 0.9
                    },
                    {
                      "mixId": "mix-1",

                      "reason": "Great dnb mix again.",
                      "why": ["\"peak\""],
                      "confidence": 0.8
                    }
                  ],
                  "clarifyingQuestion": null
                }
                """;

            AiRecommendationResponse response =
                AiRecommendationResponseValidator.ParseAndValidate(json, DefaultCatalogue, maxResults: 5);

            Assert.That(response.Results, Has.Count.EqualTo(1));
            Assert.That(response.Results[0].MixId, Is.EqualTo("mix-1"));
            Assert.That(response.Results[0].Reason, Is.EqualTo("Great dnb mix."));
            Assert.That(response.Results[0].Why, Is.EqualTo(new[] { "\"dnb\"" }));
        }
    }
}
