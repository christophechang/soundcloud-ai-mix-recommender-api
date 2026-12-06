using System;
using System.Collections.Generic;

namespace Changsta.Ai.Core.Domain
{
    public sealed class RadioStation
    {
        public required string Id { get; init; }

        public required string Slug { get; init; }

        public required string Strapline { get; init; }

        public required string Name { get; init; }

        public required string Frequency { get; init; }

        public required string Description { get; init; }

        public bool IsDefault { get; init; }

        public IReadOnlyList<string> Genres { get; init; } = Array.Empty<string>();
    }
}
