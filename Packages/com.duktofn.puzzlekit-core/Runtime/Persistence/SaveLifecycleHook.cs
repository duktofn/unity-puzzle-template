using Cysharp.Threading.Tasks;
using UnityEngine;

namespace PuzzleKit.Core
{
    public sealed class SaveLifecycleHook : MonoBehaviour
    {
        private ISaveService _saveService;
        private SessionTracker _sessionTracker;
        private ITimeService _timeService;

        public void Initialize(
            ISaveService saveService,
            SessionTracker sessionTracker = null,
            ITimeService timeService = null)
        {
            _saveService = saveService;
            _sessionTracker = sessionTracker;
            _timeService = timeService;
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus)
            {
                if (_saveService != null && _saveService.IsLoaded)
                {
                    _saveService.SaveImmediate(SaveReason.AppPause);
                }

                _sessionTracker?.OnApplicationPause(true);
            }
            else
            {
                _sessionTracker?.OnApplicationPause(false);
                if (_timeService != null)
                {
                    _timeService.SyncAsync(destroyCancellationToken).Forget();
                }
            }
        }

        private void OnApplicationQuit()
        {
            if (_saveService != null && _saveService.IsLoaded)
            {
                _saveService.SaveImmediate(SaveReason.AppQuit);
            }

            _sessionTracker?.EndSession();
        }
    }
}
