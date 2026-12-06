using System;
using System.Collections.Generic;

namespace Changsta.Ai.Interface.Api.ViewModels
{
    public sealed class RadioResponse
    {
        public required DateTimeOffset GeneratedAtUtc { get; init; }

        public required string ScheduleDate { get; init; }

        public required string Timezone { get; init; }

        public required int CurrentHour { get; init; }

        public required string DefaultStationId { get; init; }

        public IReadOnlyList<RadioStationVm> Stations { get; init; } = System.Array.Empty<RadioStationVm>();
    }
}
