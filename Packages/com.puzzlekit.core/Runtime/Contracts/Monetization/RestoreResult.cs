using System.Collections.Generic;

namespace PuzzleKit.Core
{
    public readonly struct RestoreResult
    {
        public bool Succeeded { get; }
        public IReadOnlyList<string> RestoredProductIds { get; }
        public string Error { get; }

        public RestoreResult(bool succeeded, IReadOnlyList<string> restoredProductIds, string error = null)
        {
            Succeeded = succeeded;
            RestoredProductIds = restoredProductIds;
            Error = error;
        }
    }
}
