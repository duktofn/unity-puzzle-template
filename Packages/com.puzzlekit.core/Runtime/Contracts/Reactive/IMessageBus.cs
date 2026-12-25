using System;

namespace PuzzleKit.Core
{
    public interface IMessageBus : IDisposable
    {
        void Publish<T>(in T message) where T : struct;
        IDisposable Subscribe<T>(Action<T> handler) where T : struct;
    }
}
