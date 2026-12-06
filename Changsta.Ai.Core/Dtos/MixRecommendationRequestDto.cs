using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Text;

namespace Changsta.Ai.Core.Dtos
{
    public sealed class MixRecommendationRequestDto
    {
        [StringLength(2000, MinimumLength = 1)]
        public required string Question { get; init; }

        public int MaxResults { get; init; } = 3;
    }
}