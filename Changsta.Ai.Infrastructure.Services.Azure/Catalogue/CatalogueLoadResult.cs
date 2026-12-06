using System.Collections.Generic;
using Changsta.Ai.Core.Domain;

namespace Changsta.Ai.Infrastructure.Services.Azure.Catalogue
{
    /// <summary>
    /// The two sources a catalogue is built from, plus what reading them told us. <see cref="BlobReadSucceeded"/>
    /// gates write-back: a failed blob read must never be persisted over intact data.
    /// </summary>
    internal sealed class CatalogueLoadResult
    {
        public required IReadOnlyList<Mix> BlobMixes { get; init; }

        public required IReadOnlyList<Mix> RssMixes { get; init; }

        public string? BlobETag { get; init; }

        public required bool BlobReadSucceeded { get; init; }

        /// <summary>True when genre normalisation rewrote at least one blob mix.</summary>
        public required bool BlobGenresChanged { get; init; }
    }
}
