using System;
using System.Collections.Generic;
using System.Threading;

namespace PuzzleKit.Core
{
    public sealed class MessageBus : IMessageBus
    {
        private readonly Dictionary<Type, IChannel> _channels = new Dictionary<Type, IChannel>();
        private bool _isDisposed;

        public void Publish<T>(in T message) where T : struct
        {
            if (_isDisposed)
            {
                return;
            }

            if (_channels.TryGetValue(typeof(T), out IChannel rawChannel))
            {
                ((Channel<T>)rawChannel).Publish(in message);
            }
        }

        public IDisposable Subscribe<T>(Action<T> handler) where T : struct
        {
            if (_isDisposed || handler == null)
            {
                return NoOpDisposable.Instance;
            }

            Type key = typeof(T);
            if (!_channels.TryGetValue(key, out IChannel rawChannel))
            {
                rawChannel = new Channel<T>();
                _channels.Add(key, rawChannel);
            }

            return ((Channel<T>)rawChannel).Subscribe(handler);
        }

        public void Dispose()
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            foreach (IChannel channel in _channels.Values)
            {
                channel.Clear();
            }

            _channels.Clear();
        }

        private interface IChannel
        {
            void Clear();
        }

        private sealed class Channel<T> : IChannel where T : struct
        {
            private readonly List<Action<T>> _handlers = new List<Action<T>>();
            private readonly List<Action<T>> _dispatchBuffer = new List<Action<T>>();
            private bool _isDispatching;

            public IDisposable Subscribe(Action<T> handler)
            {
                if (_handlers.Contains(handler))
                {
                    return NoOpDisposable.Instance;
                }

                _handlers.Add(handler);
                return new Subscription<T>(this, handler);
            }

            public void Unsubscribe(Action<T> handler)
            {
                _handlers.Remove(handler);
            }

            public void Publish(in T message)
            {
                int count = _handlers.Count;
                if (count == 0)
                {
                    return;
                }

                if (_isDispatching)
                {
                    Action<T>[] reentrantSnapshot = _handlers.ToArray();
                    for (int i = 0; i < reentrantSnapshot.Length; i++)
                    {
                        Action<T> handler = reentrantSnapshot[i];
                        if (_handlers.Contains(handler))
                        {
                            handler.Invoke(message);
                        }
                    }

                    return;
                }

                _isDispatching = true;
                for (int i = 0; i < count; i++)
                {
                    _dispatchBuffer.Add(_handlers[i]);
                }

                try
                {
                    for (int i = 0; i < _dispatchBuffer.Count; i++)
                    {
                        Action<T> handler = _dispatchBuffer[i];
                        if (_handlers.Contains(handler))
                        {
                            handler.Invoke(message);
                        }
                    }
                }
                finally
                {
                    _dispatchBuffer.Clear();
                    _isDispatching = false;
                }
            }

            public void Clear()
            {
                _handlers.Clear();
                _dispatchBuffer.Clear();
            }
        }

        private sealed class Subscription<T> : IDisposable where T : struct
        {
            private Channel<T> _channel;
            private Action<T> _handler;

            public Subscription(Channel<T> channel, Action<T> handler)
            {
                _channel = channel;
                _handler = handler;
            }

            public void Dispose()
            {
                Channel<T> channel = Interlocked.Exchange(ref _channel, null);
                if (channel == null)
                {
                    return;
                }

                Action<T> handler = _handler;
                _handler = null;
                channel.Unsubscribe(handler);
            }
        }
    }
}
