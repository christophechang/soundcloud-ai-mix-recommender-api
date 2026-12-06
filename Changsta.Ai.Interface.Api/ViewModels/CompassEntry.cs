using System;
using System.Collections.Generic;

namespace Changsta.Ai.Interface.Api.ViewModels
{
    public sealed class CompassEntry
    {
        public required string Slug { get; init; }

        public required string Title { get; init; }

        public required string Url { get; init; }

        public string? ImageUrl { get; init; }

        public required string Genre { get; init; }

        public required string Energy { get; init; }

        public int? Bpm { get; init; }

        public int? BpmMin { get; init; }

        public int? BpmMax { get; init; }

        public required double Warmth { get; init; }

        public IReadOnlyList<string> Moods { get; init; } = Array.Empty<string>();

        public DateTimeOffset? PublishedAt { get; init; }
    }
}
