using System;
using System.Collections.Generic;
using System.Threading;

namespace PuzzleKit.Core
{
    public sealed class AndroidBackHandler
    {
        private readonly List<PopupEntry> _popupStack = new List<PopupEntry>();
        private Action _homeExitHandler;
        private Action _gameplayPauseHandler;
        private int _nextId;

        public int ActivePopupCount => _popupStack.Count;

        public IDisposable PushPopup(Action closeAction)
        {
            if (closeAction == null)
            {
                return NoOpDisposable.Instance;
            }

            int id = ++_nextId;
            _popupStack.Add(new PopupEntry(id, closeAction));
            return new PopupToken(this, id);
        }

        public void SetHomeExitHandler(Action onHomeExit)
        {
            _homeExitHandler = onHomeExit;
        }

        public void SetGameplayPauseHandler(Action onGameplayPause)
        {
            _gameplayPauseHandler = onGameplayPause;
        }

        public bool HandleBack()
        {
            if (_popupStack.Count > 0)
            {
                int topIndex = _popupStack.Count - 1;
                Action closeAction = _popupStack[topIndex].CloseAction;
                _popupStack.RemoveAt(topIndex);
                closeAction.Invoke();
                return true;
            }

            if (_gameplayPauseHandler != null)
            {
                _gameplayPauseHandler.Invoke();
                return true;
            }

            if (_homeExitHandler != null)
            {
                _homeExitHandler.Invoke();
                return true;
            }

            return false;
        }

        public void ClearPopups()
        {
            _popupStack.Clear();
        }

        private void RemovePopup(int id)
        {
            for (int i = _popupStack.Count - 1; i >= 0; i--)
            {
                if (_popupStack[i].Id == id)
                {
                    _popupStack.RemoveAt(i);
                    return;
                }
            }
        }

        private readonly struct PopupEntry
        {
            public readonly int Id;
            public readonly Action CloseAction;

            public PopupEntry(int id, Action closeAction)
            {
                Id = id;
                CloseAction = closeAction;
            }
        }

        private sealed class PopupToken : IDisposable
        {
            private AndroidBackHandler _owner;
            private readonly int _id;

            public PopupToken(AndroidBackHandler owner, int id)
            {
                _owner = owner;
                _id = id;
            }

            public void Dispose()
            {
                AndroidBackHandler owner = Interlocked.Exchange(ref _owner, null);
                owner?.RemovePopup(_id);
            }
        }

        [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
        private sealed class NoOpDisposable : IDisposable
        {
            public static readonly NoOpDisposable Instance = new NoOpDisposable();

            public void Dispose()
            {
            }
        }
    }
}
