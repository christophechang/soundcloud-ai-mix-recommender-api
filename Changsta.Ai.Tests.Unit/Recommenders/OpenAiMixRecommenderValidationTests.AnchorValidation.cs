using System;
using Changsta.Ai.Core.Domain;
using Changsta.Ai.Infrastructure.Services.Ai.Recommenders;
using NUnit.Framework;

namespace Changsta.Ai.Tests.Unit.Recommenders
{
    public sealed partial class OpenAiMixRecommenderValidationTests
    {
        [Test]
        public void ParseAndValidate_QuotedGenreAnchor_Succeeds()
        {
            // why contains "dnb" (genre) and "peak" (energy) — both valid
            const string json = """
                {
                  "results": [{
                    "mixId": "mix-1",

                    "reason": "This mix features dnb at peak energy, perfect for your request.",
                    "why": ["\"dnb\"", "\"peak\""],
                    "confidence": 0.9
                  }],
                  "clarifyingQuestion": null
                }
                """;

            Assert.DoesNotThrow(() =>
                AiRecommendationResponseValidator.ParseAndValidate(json, DefaultCatalogue, maxResults: 3));
        }

        [Test]
        public void ParseAndValidate_QuotedMoodAnchor_Succeeds()
        {
            const string json = """
                {
                  "results": [{
                    "mixId": "mix-1",

                    "reason": "A driving and dark mix that matches your mood preference.",
                    "why": ["\"driving\"", "\"dark\""],
                    "confidence": 0.8
                  }],
                  "clarifyingQuestion": null
                }
                """;

            Assert.DoesNotThrow(() =>
                AiRecommendationResponseValidator.ParseAndValidate(json, DefaultCatalogue, maxResults: 3));
        }

        [Test]
        public void ParseAndValidate_QuotedBpmRangeAnchor_Succeeds()
        {
            // BpmMin=172, BpmMax=174 → anchor "172-174" should be valid
            const string json = """
                {
                  "results": [{
                    "mixId": "mix-1",

                    "reason": "Fast dnb mix at 172-174 BPM matching your tempo request.",
                    "why": ["\"dnb\"", "\"172-174\""],
                    "confidence": 0.85
                  }],
                  "clarifyingQuestion": null
                }
                """;

            Assert.DoesNotThrow(() =>
                AiRecommendationResponseValidator.ParseAndValidate(json, DefaultCatalogue, maxResults: 3));
        }

        [Test]
        public void ParseAndValidate_QuotedBpmPrefixAnchor_Succeeds()
        {
            // "bpm: 172-174" form should also be valid
            const string json = """
                {
                  "results": [{
                    "mixId": "mix-1",

                    "reason": "Matches your tempo preference with BPM in the 172-174 range.",
                    "why": ["\"dnb\"", "\"bpm: 172-174\""],
                    "confidence": 0.85
                  }],
                  "clarifyingQuestion": null
                }
                """;

            Assert.DoesNotThrow(() =>
                AiRecommendationResponseValidator.ParseAndValidate(json, DefaultCatalogue, maxResults: 3));
        }

        [Test]
        public void ParseAndValidate_QuotedIntroSubstringAnchor_Throws()
        {
            const string json = """
                {
                  "results": [{
                    "mixId": "mix-1",

                    "reason": "A soulful rolling journey through deep sub-bass territory.",
                    "why": ["\"dnb\"", "\"soulful and rolling\""],
                    "confidence": 0.8
                  }],
                  "clarifyingQuestion": null
                }
                """;

            Assert.Throws<InvalidOperationException>(() =>
                AiRecommendationResponseValidator.ParseAndValidate(json, DefaultCatalogue, maxResults: 3));
        }

        [Test]
        public void ParseAndValidate_QuotedArtistAnchor_Succeeds()
        {
            const string json = """
                {
                  "results": [{
                    "mixId": "mix-1",

                    "reason": "Features Calibre which matches your artist search.",
                    "why": ["\"dnb\"", "\"Calibre\""],
                    "confidence": 0.75
                  }],
                  "clarifyingQuestion": null
                }
                """;

            Assert.DoesNotThrow(() =>
                AiRecommendationResponseValidator.ParseAndValidate(json, DefaultCatalogue, maxResults: 3));
        }

        [Test]
        public void ParseAndValidate_QuotedTracklistAnchor_Succeeds()
        {
            // "Calibre - Pillow Dub" is a full tracklist line
            const string json = """
                {
                  "results": [{
                    "mixId": "mix-1",

                    "reason": "Features Calibre which matches your artist search.",
                    "why": ["\"dnb\"", "\"Calibre - Pillow Dub\""],
                    "confidence": 0.75
                  }],
                  "clarifyingQuestion": null
                }
                """;

            Assert.DoesNotThrow(() =>
                AiRecommendationResponseValidator.ParseAndValidate(json, DefaultCatalogue, maxResults: 3));
        }

        [Test]
        public void ParseAndValidate_NormalizedGenreAnchor_Succeeds()
        {
            var catalogue = new[]
            {
                new Mix
                {
                    Id = "mix-2",
                    Title = "Deep Mix",
                    Url = "https://soundcloud.com/test/deep",
                    Description = "A deep-house journey.",
                    Genre = "deep-house",
                    Energy = "low",
                    Tracklist = Array.Empty<Track>(),
                },
            };

            const string json = """
                {
                  "results": [{
                    "mixId": "mix-2",
                    "reason": "Fits a deep house request.",
                    "why": ["\"deephouse\""],
                    "confidence": 0.8
                  }],
                  "clarifyingQuestion": null
                }
                """;

            Assert.DoesNotThrow(() =>
                AiRecommendationResponseValidator.ParseAndValidate(json, catalogue, maxResults: 3));
        }

        [Test]
        public void ParseAndValidate_NonCanonicalLowAnchor_Throws()
        {
            var catalogue = new[]
            {
                new Mix
                {
                    Id = "mix-3",
                    Title = "Low Energy Mix",
                    Url = "https://soundcloud.com/test/low",
                    Description = "A slowburn deep-house journey.",
                    Genre = "deep-house",
                    Energy = "mid",
                    Tracklist = Array.Empty<Track>(),
                },
            };

            const string json = """
                {
                  "results": [{
                    "mixId": "mix-3",
                    "reason": "Fits a low-key request.",
                    "why": ["\"low\""],
                    "confidence": 0.8
                  }],
                  "clarifyingQuestion": null
                }
                """;

            Assert.Throws<InvalidOperationException>(() =>
                AiRecommendationResponseValidator.ParseAndValidate(json, catalogue, maxResults: 3));
        }

        [Test]
        public void ParseAndValidate_AnchorWithTrailingPeriod_Succeeds()
        {
            // "\"dnb\"." — trailing period should be stripped before validation
            const string json = """
                {
                  "results": [{
                    "mixId": "mix-1",

                    "reason": "Peak energy dnb mix for your listening.",
                    "why": ["\"dnb\".", "\"peak\""],
                    "confidence": 0.8
                  }],
                  "clarifyingQuestion": null
                }
                """;

            Assert.DoesNotThrow(() =>
                AiRecommendationResponseValidator.ParseAndValidate(json, DefaultCatalogue, maxResults: 3));
        }

        [Test]
        public void ParseAndValidate_UnquotedMoodToken_IsNormalisedAndSucceeds()
        {
            // "driving" without quotes — allowed as unquoted single-token fallback
            const string json = """
                {
                  "results": [{
                    "mixId": "mix-1",

                    "reason": "Driving peak energy mix.",
                    "why": ["driving", "\"peak\""],
                    "confidence": 0.7
                  }],
                  "clarifyingQuestion": null
                }
                """;

            Assert.DoesNotThrow(() =>
                AiRecommendationResponseValidator.ParseAndValidate(json, DefaultCatalogue, maxResults: 3));
        }

        [Test]
        public void ParseAndValidate_AnchorNotFoundInAnyField_Throws()
        {
            const string json = """
                {
                  "results": [{
                    "mixId": "mix-1",

                    "reason": "Great dnb mix.",
                    "why": ["\"dnb\"", "\"invented-phrase-xyz\""],
                    "confidence": 0.9
                  }],
                  "clarifyingQuestion": null
                }
                """;

            Assert.Throws<InvalidOperationException>(() =>
                AiRecommendationResponseValidator.ParseAndValidate(json, DefaultCatalogue, maxResults: 3));
        }
    }
}
