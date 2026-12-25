using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace PuzzleKit.Core
{
    public sealed class SaveLifecycleHook : MonoBehaviour
    {
        private ISaveService _saveService;

        public void Initialize(ISaveService saveService)
        {
            _saveService = saveService;
        }

        private void OnApplicationPause(bool pauseStatus)
        {
            if (pauseStatus)
            {
                TriggerSave(SaveReason.AppPause, destroyCancellationToken);
            }
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
            {
                TriggerSave(SaveReason.AppPause, destroyCancellationToken);
            }
        }

        private void OnApplicationQuit()
        {
            TriggerSave(SaveReason.AppQuit, CancellationToken.None);
        }

        private void TriggerSave(SaveReason reason, CancellationToken ct)
        {
            if (_saveService == null || !_saveService.IsLoaded)
            {
                return;
            }

            _saveService.SaveAsync(reason, ct).Forget();
        }
    }
}
