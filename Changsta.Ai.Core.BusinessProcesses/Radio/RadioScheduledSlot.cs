using System.Collections.Generic;
using Changsta.Ai.Core.Domain;

namespace Changsta.Ai.Core.BusinessProcesses.Radio
{
    internal sealed class RadioScheduledSlot
    {
        internal required int Hour { get; init; }

        internal required Mix Mix { get; init; }

        internal required RadioSlotScore Score { get; init; }

        internal IReadOnlyList<string> AuditReasons { get; init; } = System.Array.Empty<string>();

        internal IReadOnlyList<string> AuditWarnings { get; init; } = System.Array.Empty<string>();

        internal IReadOnlyList<string> RelaxedRules { get; init; } = System.Array.Empty<string>();
    }
}
