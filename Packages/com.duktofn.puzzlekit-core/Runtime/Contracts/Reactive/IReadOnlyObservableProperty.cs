using System;

namespace PuzzleKit.Core
{
    public interface IReadOnlyObservableProperty<out T>
    {
        T Value { get; }
        IDisposable Subscribe(Action<T> listener, bool notifyImmediately = true);
    }
}
