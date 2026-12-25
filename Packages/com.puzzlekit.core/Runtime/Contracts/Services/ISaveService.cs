using System.Threading;
using Cysharp.Threading.Tasks;

namespace PuzzleKit.Core
{
    public interface ISaveService
    {
        bool IsLoaded { get; }
        PlayerSaveState State { get; }
        UniTask LoadAsync(CancellationToken ct);
        UniTask SaveAsync(SaveReason reason, CancellationToken ct);
        void RegisterSection(ISaveSection section);
        void UnregisterSection(string sectionKey);
        void RequestDebouncedSave(SaveReason reason);
        void WipeAll();
    }
}
