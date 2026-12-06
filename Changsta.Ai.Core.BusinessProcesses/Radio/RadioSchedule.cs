using System.Collections.Generic;

namespace Changsta.Ai.Core.BusinessProcesses.Radio
{
    internal sealed class RadioSchedule
    {
        internal required System.DateOnly ScheduleDate { get; init; }

        internal required IReadOnlyDictionary<string, IReadOnlyList<RadioScheduledSlot>> StationSlots { get; init; }
    }
}
