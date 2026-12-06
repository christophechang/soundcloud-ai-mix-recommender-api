using System;
using System.Collections.Generic;
using System.Text;

namespace Changsta.Ai.Core.Dtos
{
    public sealed class MixRecommendationResultDto
    {
        // stable id we define (can be SoundCloud GUID or derived)
        public required string MixId { get; init; }

        public required string Title { get; init; }

        public required string Url { get; init; }

        public string? Duration { get; init; }

        public string? ImageUrl { get; init; }

        public required string Reason { get; init; }

        public required IReadOnlyList<string> Why { get; init; }

        // 0..1
        public double Confidence { get; init; }
    }
}
