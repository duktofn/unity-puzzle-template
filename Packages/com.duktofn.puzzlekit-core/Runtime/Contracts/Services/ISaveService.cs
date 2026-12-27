using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace PuzzleKit.Core
{
    public interface ISaveService
    {
        bool IsLoaded { get; }
        PlayerSaveState State { get; }
        event Action StateReloaded;
        UniTask LoadAsync(CancellationToken ct);
        UniTask<bool> SaveAsync(SaveReason reason, CancellationToken ct);
        bool SaveImmediate(SaveReason reason);
        IDisposable BeginSaveBatch(bool autoSaveOnDispose = true);
        void RegisterSection(ISaveSection section);
        void UnregisterSection(string sectionKey);
        void RequestDebouncedSave(SaveReason reason);
        void WipeAll();
    }
}
