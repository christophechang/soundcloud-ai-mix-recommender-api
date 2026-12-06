using System;
using System.Collections.Generic;

namespace Changsta.Ai.Core.Dtos
{
    public sealed class RadioScheduleResultDto
    {
        public required DateTimeOffset GeneratedAtUtc { get; init; }

        public required string ScheduleDate { get; init; }

        public required string Timezone { get; init; }

        public required int CurrentHour { get; init; }

        public required string DefaultStationId { get; init; }

        public IReadOnlyList<RadioStationScheduleDto> Stations { get; init; } = Array.Empty<RadioStationScheduleDto>();

        public IReadOnlyList<string> ValidationWarnings { get; init; } = Array.Empty<string>();
    }
}
