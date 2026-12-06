using System;

namespace Changsta.Ai.Core.Diagnostics
{
    public sealed class DiagnosticsRequest
    {
        public required DateTimeOffset Timestamp { get; init; }

        public required int StatusCode { get; init; }

        public required string Name { get; init; }

        public string? Url { get; init; }

        public double DurationMs { get; init; }

        public string? OperationId { get; init; }
    }
}
