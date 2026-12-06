namespace Changsta.Ai.Interface.Api.ViewModels
{
    public sealed class TrackSummary
    {
        public required string Artist { get; init; }

        public required string[] GenresSeen { get; init; }

        public required int RecurrenceCount { get; init; }

        public required string Title { get; init; }
    }
}
