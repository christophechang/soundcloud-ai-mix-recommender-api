using System;

namespace Changsta.Ai.Core.Domain
{
    public sealed class RelatedMixRef
    {
        public required string Title { get; init; }

        public required string Url { get; init; }

        public string? ArtworkUrl { get; init; }
    }
}
