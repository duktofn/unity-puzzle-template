using System.Threading;
using Cysharp.Threading.Tasks;

namespace PuzzleKit.Core
{
    public sealed class SaveLoadBootTask : IBootTask
    {
        private readonly ISaveService _saveService;
        private readonly AudioService _audioService;

        public SaveLoadBootTask(ISaveService saveService, AudioService audioService = null)
        {
            _saveService = saveService;
            _audioService = audioService;
        }

        public BootStage Stage => BootStage.LocalCritical;
        public int Order => 10;

        public async UniTask ExecuteAsync(CancellationToken ct)
        {
            await _saveService.LoadAsync(ct);
            _audioService?.SyncFromSave();
        }
    }
}
