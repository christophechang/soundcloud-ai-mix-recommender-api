using System.Collections.Generic;
using Changsta.Ai.Core.Domain;
using NUnit.Framework;

namespace Changsta.Ai.Tests.Unit.Recommenders
{
    [TestFixture]
    public sealed partial class OpenAiMixRecommenderValidationTests
    {
        private static readonly Mix DefaultMix = new()
        {
            Id = "mix-1",
            Title = "Test Mix",
            Url = "https://soundcloud.com/test/mix",
            Description = "A soulful and rolling dnb journey through deep sub-bass territory",
            Genre = "dnb",
            Energy = "peak",
            BpmMin = 172,
            BpmMax = 174,
            Moods = new[] { "driving", "dark", "rolling" },
            Tracklist = new[] { new Track { Artist = "Calibre", Title = "Pillow Dub" }, new Track { Artist = "Noisia", Title = "Shellcase" } },
        };

        private static readonly IReadOnlyList<Mix> DefaultCatalogue = new[] { DefaultMix };
    }
}
