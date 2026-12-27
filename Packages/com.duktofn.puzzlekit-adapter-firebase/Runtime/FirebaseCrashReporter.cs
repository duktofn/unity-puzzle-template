#if PUZZLEKIT_FIREBASE || PUZZLEKIT_FIREBASE_CRASHLYTICS
using System;
using System.Collections.Generic;
using Firebase.Crashlytics;
using PuzzleKit.Core;

namespace PuzzleKit.Adapters.Firebase
{
    public sealed class FirebaseCrashReporter : ICrashReporter, IDisposable
    {
        private const int MaxBufferedEntries = 32;

        private enum EntryKind
        {
            Exception,
            CustomKey,
            Log
        }

        private readonly struct PendingEntry
        {
            public readonly EntryKind Kind;
            public readonly Exception Exception;
            public readonly string Key;
            public readonly string Value;

            public PendingEntry(EntryKind kind, Exception exception, string key, string value)
            {
                Kind = kind;
                Exception = exception;
                Key = key;
                Value = value;
            }
        }

        private readonly FirebaseBootstrap _bootstrap;
        private readonly Queue<PendingEntry> _pending = new Queue<PendingEntry>();
        private bool _subscribed;

        public FirebaseCrashReporter(FirebaseBootstrap bootstrap = null)
        {
            _bootstrap = bootstrap;
            if (_bootstrap != null && !_bootstrap.IsReady)
            {
                _bootstrap.Ready += HandleBootstrapReady;
                _subscribed = true;
            }
        }

        public void RecordException(Exception exception)
        {
            if (exception == null)
            {
                return;
            }

            if (ShouldBuffer())
            {
                Enqueue(new PendingEntry(EntryKind.Exception, exception, null, null));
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

            string normalized = value ?? string.Empty;
            if (ShouldBuffer())
            {
                Enqueue(new PendingEntry(EntryKind.CustomKey, null, key, normalized));
                return;
            }

            Crashlytics.SetCustomKey(key, normalized);
        }

        public void Log(string message)
        {
            if (string.IsNullOrEmpty(message))
            {
                return;
            }

            if (ShouldBuffer())
            {
                Enqueue(new PendingEntry(EntryKind.Log, null, null, message));
                return;
            }

            Crashlytics.Log(message);
        }

        public void Dispose()
        {
            Unsubscribe();
            _pending.Clear();
        }

        private bool ShouldBuffer()
        {
            return _bootstrap != null && !_bootstrap.IsReady;
        }

        private void Enqueue(PendingEntry entry)
        {
            if (_pending.Count >= MaxBufferedEntries)
            {
                _pending.Dequeue();
            }

            _pending.Enqueue(entry);
        }

        private void HandleBootstrapReady()
        {
            Unsubscribe();
            while (_pending.Count > 0)
            {
                PendingEntry entry = _pending.Dequeue();
                switch (entry.Kind)
                {
                    case EntryKind.Exception:
                        Crashlytics.LogException(entry.Exception);
                        break;
                    case EntryKind.CustomKey:
                        Crashlytics.SetCustomKey(entry.Key, entry.Value);
                        break;
                    case EntryKind.Log:
                        Crashlytics.Log(entry.Value);
                        break;
                }
            }
        }

        private void Unsubscribe()
        {
            if (_subscribed && _bootstrap != null)
            {
                _bootstrap.Ready -= HandleBootstrapReady;
                _subscribed = false;
            }
        }
    }
}
#endif
