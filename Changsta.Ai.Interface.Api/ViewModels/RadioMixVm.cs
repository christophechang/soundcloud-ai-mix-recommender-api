using System;
using System.Collections.Generic;
using Changsta.Ai.Core.Domain;

namespace Changsta.Ai.Interface.Api.ViewModels
{
    public sealed class RadioMixVm
    {
        public required string Id { get; init; }

        public required string Title { get; init; }

        public required string Url { get; init; }

        public string? Intro { get; init; }

        public string? ImageUrl { get; init; }

        public required string Genre { get; init; }

        public required string Energy { get; init; }

        public int? Bpm { get; init; }

        public IReadOnlyList<string> Moods { get; init; } = Array.Empty<string>();

        public DateTimeOffset? PublishedAt { get; init; }

        public int? Duration { get; init; }

        public IReadOnlyList<Track> Tracklist { get; init; } = Array.Empty<Track>();
    }
}
