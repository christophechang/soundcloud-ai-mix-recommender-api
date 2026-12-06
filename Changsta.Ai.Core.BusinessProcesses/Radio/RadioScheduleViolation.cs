namespace Changsta.Ai.Core.BusinessProcesses.Radio
{
    internal enum RadioScheduleRule
    {
        SlotCountMismatch,
        GenreMismatch,
        SameStationSameDayRepeat,
        SameHourCrossStationDuplicate,
    }

    internal sealed class RadioScheduleViolation
    {
        internal required string StationId { get; init; }

        internal required RadioScheduleRule Rule { get; init; }

        internal required string Description { get; init; }

        internal int? Hour { get; init; }

        internal string? MixId { get; init; }
    }
}
