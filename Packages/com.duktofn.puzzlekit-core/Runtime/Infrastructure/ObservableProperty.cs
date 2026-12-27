using System;
using System.Collections.Generic;
using System.Threading;

namespace PuzzleKit.Core
{
    public sealed class ObservableProperty<T> : IReadOnlyObservableProperty<T>, IDisposable
    {
        private T _value;
        private Action<T>[] _listeners = Array.Empty<Action<T>>();
        private int _version;
        private bool _isDisposed;

        public ObservableProperty(T initialValue = default)
        {
            _value = initialValue;
        }

        public T Value
        {
            get => _value;
            set => SetValue(value);
        }

        public void SetValue(T newValue)
        {
            if (_isDisposed || EqualityComparer<T>.Default.Equals(_value, newValue))
            {
                return;
            }

            _value = newValue;
            int version = ++_version;
            Action<T>[] snapshot = _listeners;
            for (int i = 0; i < snapshot.Length; i++)
            {
                if (_isDisposed || _version != version)
                {
                    return;
                }

                Action<T> listener = snapshot[i];
                if (Array.IndexOf(_listeners, listener) < 0)
                {
                    continue;
                }

                listener.Invoke(newValue);
            }
        }

        public IDisposable Subscribe(Action<T> listener, bool notifyImmediately = true)
        {
            if (_isDisposed || listener == null)
            {
                return NoOpDisposable.Instance;
            }

            if (Array.IndexOf(_listeners, listener) >= 0)
            {
                return NoOpDisposable.Instance;
            }

            int oldLength = _listeners.Length;
            Action<T>[] next = new Action<T>[oldLength + 1];
            Array.Copy(_listeners, next, oldLength);
            next[oldLength] = listener;
            _listeners = next;

            Subscription token = new Subscription(this, listener);
            if (notifyImmediately)
            {
                try
                {
                    listener.Invoke(_value);
                }
                catch
                {
                    Unsubscribe(listener);
                    throw;
                }
            }

            return token;
        }

        public void Dispose()
        {
            _isDisposed = true;
            _listeners = Array.Empty<Action<T>>();
        }

        private void Unsubscribe(Action<T> listener)
        {
            if (_isDisposed)
            {
                return;
            }

            int index = Array.IndexOf(_listeners, listener);
            if (index < 0)
            {
                return;
            }

            int oldLength = _listeners.Length;
            if (oldLength == 1)
            {
                _listeners = Array.Empty<Action<T>>();
                return;
            }

            Action<T>[] next = new Action<T>[oldLength - 1];
            if (index > 0)
            {
                Array.Copy(_listeners, 0, next, 0, index);
            }

            if (index < oldLength - 1)
            {
                Array.Copy(_listeners, index + 1, next, index, oldLength - index - 1);
            }

            _listeners = next;
        }

        private sealed class Subscription : IDisposable
        {
            private ObservableProperty<T> _owner;
            private Action<T> _listener;

            public Subscription(ObservableProperty<T> owner, Action<T> listener)
            {
                _owner = owner;
                _listener = listener;
            }

            public void Dispose()
            {
                ObservableProperty<T> owner = Interlocked.Exchange(ref _owner, null);
                if (owner == null)
                {
                    return;
                }

                Action<T> listener = _listener;
                _listener = null;
                owner.Unsubscribe(listener);
            }
        }
    }
}
