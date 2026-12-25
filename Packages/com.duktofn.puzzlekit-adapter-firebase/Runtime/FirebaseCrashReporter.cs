#if PUZZLEKIT_FIREBASE || PUZZLEKIT_FIREBASE_CRASHLYTICS
using System;
using Firebase.Crashlytics;
using PuzzleKit.Core;

namespace PuzzleKit.Adapters.Firebase
{
    public sealed class FirebaseCrashReporter : ICrashReporter
    {
        public void RecordException(Exception exception)
        {
            if (exception == null)
            {
                return;
            }

            Crashlytics.LogException(exception);
        }

        public void SetCustomKey(string key, string value)
        {
            if (string.IsNullOrEmpty(key))
            {
                return;
            }

            Crashlytics.SetCustomKey(key, value ?? string.Empty);
        }

        public void Log(string message)
        {
            if (string.IsNullOrEmpty(message))
            {
                return;
            }

            Crashlytics.Log(message);
        }
    }
}
#endif
