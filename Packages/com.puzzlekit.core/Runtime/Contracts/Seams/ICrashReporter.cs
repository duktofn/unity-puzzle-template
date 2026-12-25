using System;

namespace PuzzleKit.Core
{
    public interface ICrashReporter
    {
        void RecordException(Exception exception);
        void SetCustomKey(string key, string value);
        void Log(string message);
    }
}
