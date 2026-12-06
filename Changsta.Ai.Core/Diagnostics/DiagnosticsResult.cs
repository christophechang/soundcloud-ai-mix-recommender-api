using System;
using System.Collections.Generic;

namespace Changsta.Ai.Core.Diagnostics
{
    public sealed class DiagnosticsResult
    {
        public required DateTimeOffset GeneratedAt { get; init; }

        public required int WindowHours { get; init; }

        public IReadOnlyList<DiagnosticsRequest> Requests { get; init; } = Array.Empty<DiagnosticsRequest>();

        public IReadOnlyList<DiagnosticsException> Exceptions { get; init; } = Array.Empty<DiagnosticsException>();
    }
}
