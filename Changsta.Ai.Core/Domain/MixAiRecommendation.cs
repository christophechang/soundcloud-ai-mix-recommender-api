namespace Changsta.Ai.Core.Domain
{
    public sealed class MixAiRecommendation
    {
        public required string MixId { get; init; }

        public required string Reason { get; init; }

        public required IReadOnlyList<string> Why { get; init; }

        public double Confidence { get; init; }

        public required string Title { get; init; }

        public required string Url { get; init; }
    }
}