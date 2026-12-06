using System.Collections.Generic;

namespace Changsta.Ai.Interface.Api.ViewModels
{
    public sealed class RadioStationVm
    {
        public required string Id { get; init; }

        public required string Slug { get; init; }

        public required string Strapline { get; init; }

        public required string Name { get; init; }

        public required string Frequency { get; init; }

        public required string Description { get; init; }

        public bool IsDefault { get; init; }

        public IReadOnlyList<string> Genres { get; init; } = System.Array.Empty<string>();

        public required RadioSlotVm CurrentSlot { get; init; }

        public IReadOnlyList<RadioSlotVm> TodaySlots { get; init; } = System.Array.Empty<RadioSlotVm>();
    }
}
