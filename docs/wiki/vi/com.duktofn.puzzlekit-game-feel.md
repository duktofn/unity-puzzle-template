# PuzzleKit Game Feel (`com.duktofn.puzzlekit-game-feel`)

[Read the English version](../com.duktofn.puzzlekit-game-feel.md)

**Phiên bản:** `0.3.1` · **Tag:** `com.duktofn.puzzlekit-game-feel@0.3.1` · **Namespace:** `PuzzleKit.GameFeel` · **Unity:** `6000.7` (6.7 LTS)

Bộ preset hiệu ứng UI chạy bằng PrimeTween, các hàm hỗ trợ game-feel dùng unscaled time và hiệu ứng xu bay/văng dạng pool cho game dùng PuzzleKit.

---

## Cài đặt

Thêm scoped registry của PrimeTween và các gói phụ thuộc vào `Packages/manifest.json` của dự án:

```json
{
  "scopedRegistries": [
    {
      "name": "OpenUPM / npmjs (PrimeTween)",
      "url": "https://registry.npmjs.org",
      "scopes": ["com.kyrylokuzyk"]
    }
  ],
  "dependencies": {
    "com.cysharp.unitask": "https://github.com/Cysharp/UniTask.git?path=src/UniTask/Assets/Plugins/UniTask#2.5.12",
    "jp.hadashikick.vcontainer": "https://github.com/hadashiA/VContainer.git?path=VContainer/Assets/VContainer#1.20.0",
    "com.kyrylokuzyk.primetween": "1.5.3",
    "com.unity.ugui": "2.7.0",
    "com.duktofn.puzzlekit-core": "https://github.com/duktofn/unity-puzzle-template.git?path=/Packages/com.duktofn.puzzlekit-core#com.duktofn.puzzlekit-core@0.3.0",
    "com.duktofn.puzzlekit-game-feel": "https://github.com/duktofn/unity-puzzle-template.git?path=/Packages/com.duktofn.puzzlekit-game-feel#com.duktofn.puzzlekit-game-feel@0.3.1"
  }
}
```

---

## Tạo và tinh chỉnh `UIGameFeelPreset`

Tạo asset preset trong cửa sổ Project bằng thao tác:

**Right-click > Create > PuzzleKit > UI > Game Feel Preset** (`fileName = "UIGameFeelPreset"`).

Mọi trường đều được serialize trên `ScriptableObject` và mở dưới dạng property chỉ đọc ở runtime (cấu hình bất biến):

| Property | Mặc định | Dùng bởi |
|---|---:|---|
| `ButtonPressScale` | `0.92` | `PlayButtonPress` |
| `ButtonPressDuration` | `0.08` s | `PlayButtonPress` |
| `ButtonReleaseDuration` | `0.16` s | `PlayButtonRelease`, `PlayButtonPunch` |
| `ButtonPunchStrength` | `0.12` | `PlayButtonPunch` |
| `PopupDimAlpha` | `0.6` | `PlayPopupShow` |
| `PopupDimDuration` | `0.2` s | `PlayPopupShow` |
| `PopupStartScale` | `0.85` | `PlayPopupShow`, `PlayPopupHide` |
| `PopupShowDuration` | `0.28` s | `PlayPopupShow` |
| `PopupHideDuration` | `0.16` s | `PlayPopupHide` |
| `TabSpringDuration` | `0.22` s | `PlayTabSpring` |
| `CoinFlyDuration` | `0.55` s | Thời gian tham chiếu cho hiệu ứng xu bay |
| `CounterRollDuration` | `0.4` s | `PlayCounterRoll` |
| `ProgressFillDuration` | `0.35` s | `PlayProgressFill` |
| `ErrorShakeStrength` | `(14, 0, 0)` | `PlayErrorShake` |
| `ErrorShakeDuration` | `0.3` s | `PlayErrorShake` |
| `ErrorShakeFrequency` | `18` | `PlayErrorShake` |

---

## API `UIGameFeelPlayer`

Lớp static helper (`PuzzleKit.GameFeel.UIGameFeelPlayer`). Mọi hàm đều chạy với `useUnscaledTime: true` để hiệu ứng UI vẫn mượt ngay cả khi `Time.timeScale == 0`.

| Phương thức | Chữ ký | Hành vi |
|---|---|---|
| `PlayButtonPress` | `(Transform target, UIGameFeelPreset preset, float? durationOverride = null)` | Dừng các tween đang chạy trên `target`; thu nhỏ về `ButtonPressScale` (`Ease.OutQuad`). |
| `PlayButtonRelease` | `(Transform target, UIGameFeelPreset preset, float? durationOverride = null)` | Dừng các tween đang chạy trên `target`; nảy về `Vector3.one` (`Ease.OutBack`). |
| `PlayButtonPunch` | `(Transform target, UIGameFeelPreset preset, float? durationOverride = null)` | Gọi `Tween.PunchScale` cộng thêm với `ButtonPunchStrength` và `ButtonReleaseDuration`. |
| `PlayPopupShow` | `(Transform panel, CanvasGroup backdrop, UIGameFeelPreset preset, float? durationOverride = null)` | Dừng các tween đối nghịch trên cả hai; làm hiện dần `backdrop` `0 -> PopupDimAlpha` (`Ease.OutQuad`) và phóng to `panel` `PopupStartScale -> 1` (`Ease.OutBack`). |
| `PlayPopupHide` | `(Transform panel, CanvasGroup backdrop, UIGameFeelPreset preset, float? durationOverride = null)` | Dừng các tween đối nghịch trên cả hai; làm mờ dần `backdrop -> 0` (`Ease.InQuad`) và thu nhỏ `panel -> PopupStartScale` (`Ease.InBack`). Trả về `backdropTween` nếu `panel == null`. |
| `PlayTabSpring` | `(Transform target, Vector3 targetScale, UIGameFeelPreset preset, float? durationOverride = null)` | Dừng các tween đang chạy trên `target`; đổi tỉ lệ về `targetScale` (`Ease.OutBack`). |
| `PlayCounterRoll` | `(long fromValue, long toValue, UIGameFeelPreset preset, Action<long> onValueChanged, float? durationOverride = null)` | Cuộn số dư `long` theo `Ease.OutCubic` bằng phép toán `decimal` (`(long)Math.Round(from + ((decimal)to - from) * (decimal)t)`) để tránh sai số `float`/`double`. |
| `PlayCounterRoll` (gắn target) | `(UnityEngine.Object target, long fromValue, long toValue, UIGameFeelPreset preset, Action<long> onValueChanged, float? durationOverride = null)` | Cùng phép cuộn `decimal` chính xác, nhưng gắn với `target` để PrimeTween tự dừng khi view bị hủy. |
| `PlayProgressFill` | `(Image fillImage, float targetFill, UIGameFeelPreset preset, float? durationOverride = null)` | Dừng các tween đang chạy trên `fillImage`; tween `fillAmount` về `Mathf.Clamp01(targetFill)` (`Ease.OutCubic`). |
| `PlayErrorShake` | `(Transform target, UIGameFeelPreset preset, float? durationOverride = null)` | Gọi `Tween.ShakeLocalPosition` với `ErrorShakeStrength`, `ErrorShakeDuration` và `ErrorShakeFrequency`. |

### Đảm bảo hành vi

- **An toàn với `null`:** Truyền `null` cho `target`, `panel`, `fillImage`, `preset` hoặc `onValueChanged` sẽ trả về `default` mà không ném lỗi *(trừ `PlayPopupHide`: trả về `backdropTween` khi `panel` là `null` và `backdrop` khác `null`)*. Trong `PlayPopupShow` / `PlayPopupHide`, `backdrop` vẫn chạy hiệu ứng kể cả khi `panel` là `null` (và ngược lại).
- **Hủy tween đối nghịch:** `PlayButtonPress`, `PlayButtonRelease`, `PlayPopupShow`, `PlayPopupHide`, `PlayTabSpring` và `PlayProgressFill` đều gọi `Tween.StopAll(...)` trước khi chạy mới để bấm nhanh hoặc đóng/mở liên tục không bị xung đột.
- **Cuộn số `long` chính xác:** Nếu `fromValue == toValue`, `PlayCounterRoll` gọi `onValueChanged(toValue)` đồng bộ ngay lập tức và trả về `default`. Nên ưu tiên overload nhận `UnityEngine.Object target` cho bộ đếm HUD trên MonoBehaviour.

### Ví dụ sử dụng

```csharp
using System;
using System.Globalization;
using PrimeTween;
using PuzzleKit.GameFeel;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class ExampleHudController : MonoBehaviour
{
    [SerializeField] private UIGameFeelPreset _preset;
    [SerializeField] private RectTransform _popupCard;
    [SerializeField] private CanvasGroup _backdrop;
    [SerializeField] private TMP_Text _coinText;
    [SerializeField] private Image _progressFill;

    private long _displayedCoins;
    private Tween _rollTween;

    public void OpenPopup() => UIGameFeelPlayer.PlayPopupShow(_popupCard, _backdrop, _preset);

    public void ClosePopup() => UIGameFeelPlayer.PlayPopupHide(_popupCard, _backdrop, _preset);

    public void RollCoinsTo(long newBalance)
    {
        _rollTween.Stop();
        _rollTween = UIGameFeelPlayer.PlayCounterRoll(
            this,
            _displayedCoins,
            newBalance,
            _preset,
            value =>
            {
                _displayedCoins = value;
                Span<char> buf = stackalloc char[24];
                if (value.TryFormat(buf, out int len, ReadOnlySpan<char>.Empty, CultureInfo.InvariantCulture))
                {
                    _coinText.SetText(buf.Slice(0, len));
                }
            });
    }

    public void SetProgress(float normalized) => UIGameFeelPlayer.PlayProgressFill(_progressFill, normalized, _preset);

    public void ShakeOnInsufficientFunds(Transform buttonTransform) => UIGameFeelPlayer.PlayErrorShake(buttonTransform, _preset);
}
```

---

## Hiệu ứng tiền tệ (`CurrencyFlyAnimation` & `CurrencyScatterAnimation`)

Cả hai đều kế thừa từ `CurrencyFxBase : MonoBehaviour`, khởi tạo sẵn pool gồm các đồng xu `UnityEngine.UI.Image` (`raycastTarget = false`) trong `Awake()` và giới hạn dung lượng giữ lại ở `Mathf.Max(_coinCount * 2, 32)`.

### Cấu hình nền dùng chung (`CurrencyFxBase`)

| Nhóm | Trường serialized | Mặc định | Property / Phương thức runtime |
|---|---|---:|---|
| Phân lớp | `_alwaysOnTop` | `true` | Chuyển các đồng xu lên overlay canvas dùng chung (`CurrencyFxOverlay`). |
| Phân lớp | `_overlaySortingOrder` | `32767` | Sorting order trên `[PuzzleKit_CurrencyFx_OverlayCanvas]`. |
| Phân lớp | `_finishWhenDisabled` | `false` | Nếu `true`, xu đang bay vẫn tiếp tục hoàn tất khi host này bị tắt (vẫn bị hủy ở `OnDestroy`). |
| Hình ảnh | `_coinSprite`, `_coinTint`, `_coinSize`, `_container` | `null`, `white`, `(48, 48)`, `null` | `CoinSprite`, `CoinTint`, `CoinSize`; `_container` chỉ dùng khi `_alwaysOnTop == false`. |
| Bắn xu | `_coinCount` | `12` (`15` trên Scatter) | `CoinCount`, `ActiveCoinCount` (chỉ đọc). |
| Âm thanh | `_burstClip` | `null` | Phát qua `IAudioService.PlaySfx` sau khi gọi `SetAudioService(IAudioService)`. |

### Lớp phủ Overlay (`CurrencyFxOverlay`)

Khi `_alwaysOnTop` là `true` (mặc định), `CurrencyFxBase` tìm hoặc tạo một `ScreenSpaceOverlay` canvas dạng `DontDestroyOnLoad` tên là `[PuzzleKit_CurrencyFx_OverlayCanvas]` thông qua helper nội bộ `CurrencyFxOverlay` (cũng có thể truy cập qua `CurrencyFxBase.GetOrCreateOverlayContainer(int sortingOrder = 32767)`). Lớp này sao chép cấu hình `CanvasScaler` của scene hiện tại (mặc định dự phòng là `1080x2340` chế độ `Expand`) và xóa cache static tại `RuntimeInitializeLoadType.SubsystemRegistration` để an toàn khi tắt Domain Reload.

### `CurrencyFlyAnimation`

Bắn xu tỏa quanh điểm xuất phát, dừng nhẹ rồi bay lần lượt vào `RectTransform` đích (`_defaultTarget` hoặc tham số `target` mỗi lần gọi), kèm hiệu ứng nảy scale ở đích và tăng dần cao độ (pitch) tiếng xu.

- **Phương thức:**
  - `PlayFromTransform(Transform source, RectTransform target = null)` — lấy `source.position` và tự tìm camera của root canvas chứa `source` (chạy tốt cho Screen Space Overlay, Screen Space Camera và transform 3D).
  - `Play(Vector3 startPos, RectTransform target = null, bool isScreenPos = false)` — truyền tọa độ world (`isScreenPos: false`, quy đổi bằng `Camera.main`) hoặc tọa độ pixel màn hình (`isScreenPos: true`).
  - `PlayFromScreenCenter(RectTransform target = null)` — bắn xu từ chính giữa màn hình.
  - `UniTask PlayAsync(Vector3 startPos, RectTransform target = null, bool isScreenPos = false, Transform sourceTransform = null, CancellationToken externalCt = default, Action onCoinArrived = null)` — bản awaitable hỗ trợ cancellation và callback khi từng đồng xu tới đích.
- **Sự kiện:** `OnCoinArrived`, `OnAllCoinsArrived`, `OnCoinTickPitch` (`Action<float>`, tăng theo `_coinPitchStep` đến tối đa `_maxCoinPitch`).
- **Audio clip:** `_burstClip` (khi bắn ra), `_tickClip` (mỗi đồng xu tới đích), `_completeClip` (tất cả xu đã tới). Gắn service âm thanh một lần qua `flyFx.SetAudioService(audioService)`.
- **Tham số chính trong Inspector:** `_defaultTarget`, `_burstRadius` (`150`), `_burstDuration` (`0.35`), `_startFlyDelay` (`0.08`), `_flyDuration` (`0.55`), `_staggerInterval` (`0.03`), `_randomizeFlyOrder` (`true`), `_speedMultiplier` (`1.4`), `_targetPunchScale` (`0.14`), `_targetPunchDuration` (`0.18`).

### `CurrencyScatterAnimation`

Bắn xu tỏa ra xung quanh, giữ lại một nhịp rồi thu nhỏ dần và biến mất theo thứ tự lệch nhịp (phù hợp cho hiệu ứng thưởng không cần đích trên HUD).

- **Phương thức:**
  - `PlayFromTransform(Transform source)`
  - `Play(Vector3 startPos, bool isScreenPos = false)` — tọa độ world (`isScreenPos: false`) hoặc tọa độ pixel màn hình (`isScreenPos: true`).
  - `PlayFromScreenCenter()`
  - `UniTask PlayAsync(Vector3 startPos, bool isScreenPos = false, Transform sourceTransform = null, CancellationToken externalCt = default)`
- **Sự kiện:** `OnCoinDisappeared`, `OnAllCoinsDisappeared`.
- **Tham số chính trong Inspector:** `_coinCount` (`15`), `_scatterRadius` (`160`), `_scatterDuration` (`0.4`), `_delayBeforeShrink` (`0.6`), `_shrinkDuration` (`0.25`), `_shrinkStaggerInterval` (`0.02`).

### Ví dụ sử dụng

```csharp
using System.Threading;
using Cysharp.Threading.Tasks;
using PuzzleKit.Core;
using PuzzleKit.GameFeel;
using UnityEngine;

public sealed class RewardFxBridge : MonoBehaviour
{
    [SerializeField] private CurrencyFlyAnimation _coinFlyFx;
    [SerializeField] private CurrencyScatterAnimation _scatterFx;
    [SerializeField] private RectTransform _hudCoinPill;

    public void BindAudio(IAudioService audioService)
    {
        _coinFlyFx.SetAudioService(audioService);
        _scatterFx.SetAudioService(audioService);
    }

    public void FlyFromButton(Transform claimButton) =>
        _coinFlyFx.PlayFromTransform(claimButton, _hudCoinPill);

    public UniTask FlyFromWorldAsync(Vector3 worldPos, CancellationToken ct) =>
        _coinFlyFx.PlayAsync(worldPos, _hudCoinPill, isScreenPos: false, externalCt: ct);

    public void ScatterAtWorld(Vector3 worldPos) =>
        _scatterFx.Play(worldPos, isScreenPos: false);
}
```

### Quy tắc đặt host bắt buộc

> [!WARNING]
> **Đặt host `CurrencyFlyAnimation` và `CurrencyScatterAnimation` bên ngoài root popup sẽ bị tắt khi nhận thưởng.**
>
> 1. `PlayAsync` thoát ngay lập tức nếu `!isActiveAndEnabled`.
> 2. Theo mặc định (`_finishWhenDisabled = false`), `CurrencyFxBase.OnDisable()` sẽ hủy các lượt đang chạy và trả toàn bộ xu đang bay về pool.
>
> Hãy đặt FX host dưới một parent luôn active (ví dụ trực tiếp dưới `ContentRoot` cạnh HUD, giống cách `UILayoutBuilder` làm trong `MainMenuLayout.prefab`) **và/hoặc** bật `_finishWhenDisabled = true` cùng với `_alwaysOnTop = true` để xu vẫn bay hết hành trình trên overlay canvas ngay cả khi canvas cha của host bị tắt giữa chừng.

---

[Trang chủ Wiki](Home.md) · [Core (`com.duktofn.puzzlekit-core`)](com.duktofn.puzzlekit-core.md) · [UI Layout (`com.duktofn.puzzlekit-ui-layout`)](com.duktofn.puzzlekit-ui-layout.md) · [Game Editor (`com.duktofn.puzzlekit-game-editor`)](com.duktofn.puzzlekit-game-editor.md)
