using System.Threading;
using Cysharp.Threading.Tasks;

namespace PuzzleKit.UILayout
{
    public interface IHomePopup
    {
        string PopupId { get; }
        bool IsOpen { get; }
        UniTask ShowAsync(CancellationToken ct);
        void CloseImmediate();
    }
}
