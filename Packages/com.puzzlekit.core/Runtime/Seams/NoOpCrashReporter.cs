using System;

namespace PuzzleKit.Core
{
    public sealed class NoOpCrashReporter : ICrashReporter
    {
        public void RecordException(Exception exception)
        {
        }

        public void SetCustomKey(string key, string value)
        {
        }

        public void Log(string message)
        {
        }
    }
}
