using System;

namespace PuzzleKit.Core
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    internal sealed class NoOpDisposable : IDisposable
    {
        public static readonly NoOpDisposable Instance = new NoOpDisposable();

        private NoOpDisposable()
        {
        }

        public void Dispose()
        {
        }
    }
}
