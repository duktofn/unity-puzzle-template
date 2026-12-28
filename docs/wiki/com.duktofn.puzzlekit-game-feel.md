# PuzzleKit Game Feel (`com.duktofn.puzzlekit-game-feel`)

[Đọc bản tiếng Việt](vi/com.duktofn.puzzlekit-game-feel.md)

**Version:** `0.3.1` · **Tag:** `com.duktofn.puzzlekit-game-feel@0.3.1` · **Namespace:** `PuzzleKit.GameFeel` · **Unity:** `6000.7` (6.7 LTS)

PrimeTween-powered UI animation presets, unscaled-time game-feel helpers, and pooled currency fly/scatter FX for PuzzleKit games.

---

## Install

Add the PrimeTween scoped registry and dependencies to your game's `Packages/manifest.json`:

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

## Creating & Tuning `UIGameFeelPreset`

Create a preset asset in the Project window via:

**Right-click > Create > PuzzleKit > UI > Game Feel Preset** (`fileName = "UIGameFeelPreset"`).

All fields are serialized on the `ScriptableObject` and exposed as read-only properties at runtime (immutable config):

| Property | Default | Used By |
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
| `CoinFlyDuration` | `0.55` s | Reference timing for currency fly |
| `CounterRollDuration` | `0.4` s | `PlayCounterRoll` |
| `ProgressFillDuration` | `0.35` s | `PlayProgressFill` |
| `ErrorShakeStrength` | `(14, 0, 0)` | `PlayErrorShake` |
| `ErrorShakeDuration` | `0.3` s | `PlayErrorShake` |
| `ErrorShakeFrequency` | `18` | `PlayErrorShake` |

---

## `UIGameFeelPlayer` API

Static helper (`PuzzleKit.GameFeel.UIGameFeelPlayer`). Every method runs with `useUnscaledTime: true` so UI animations keep working while `Time.timeScale == 0`.

| Method | Signature | Behavior |
|---|---|---|
| `PlayButtonPress` | `(Transform target, UIGameFeelPreset preset, float? durationOverride = null)` | Stops active tweens on `target`; scales to `ButtonPressScale` (`Ease.OutQuad`). |
| `PlayButtonRelease` | `(Transform target, UIGameFeelPreset preset, float? durationOverride = null)` | Stops active tweens on `target`; springs back to `Vector3.one` (`Ease.OutBack`). |
| `PlayButtonPunch` | `(Transform target, UIGameFeelPreset preset, float? durationOverride = null)` | Additive `Tween.PunchScale` using `ButtonPunchStrength` and `ButtonReleaseDuration`. |
| `PlayPopupShow` | `(Transform panel, CanvasGroup backdrop, UIGameFeelPreset preset, float? durationOverride = null)` | Stops opposing tweens on both; fades `backdrop` `0 -> PopupDimAlpha` (`Ease.OutQuad`) and scales `panel` `PopupStartScale -> 1` (`Ease.OutBack`). |
| `PlayPopupHide` | `(Transform panel, CanvasGroup backdrop, UIGameFeelPreset preset, float? durationOverride = null)` | Stops opposing tweens on both; fades `backdrop -> 0` (`Ease.InQuad`) and scales `panel -> PopupStartScale` (`Ease.InBack`). Returns `backdropTween` if `panel == null`. |
| `PlayTabSpring` | `(Transform target, Vector3 targetScale, UIGameFeelPreset preset, float? durationOverride = null)` | Stops active tweens on `target`; scales to `targetScale` (`Ease.OutBack`). |
| `PlayCounterRoll` | `(long fromValue, long toValue, UIGameFeelPreset preset, Action<long> onValueChanged, float? durationOverride = null)` | Rolls `long` balance with `Ease.OutCubic` using `decimal` math (`(long)Math.Round(from + ((decimal)to - from) * (decimal)t)`) to avoid `float`/`double` drift. |
| `PlayCounterRoll` (target-bound) | `(UnityEngine.Object target, long fromValue, long toValue, UIGameFeelPreset preset, Action<long> onValueChanged, float? durationOverride = null)` | Same exact `decimal` roll, bound to `target` so PrimeTween stops automatically if the view is destroyed. |
| `PlayProgressFill` | `(Image fillImage, float targetFill, UIGameFeelPreset preset, float? durationOverride = null)` | Stops active tweens on `fillImage`; tweens `fillAmount` to `Mathf.Clamp01(targetFill)` (`Ease.OutCubic`). |
| `PlayErrorShake` | `(Transform target, UIGameFeelPreset preset, float? durationOverride = null)` | `Tween.ShakeLocalPosition` with `ErrorShakeStrength`, `ErrorShakeDuration`, and `ErrorShakeFrequency`. |

### Guarantees

- **Null safety:** Passing `null` for `target`, `panel`, `fillImage`, `preset`, or `onValueChanged` returns `default` without throwing *(except `PlayPopupHide`, which returns `backdropTween` when `panel` is `null` and `backdrop` is non-null)*. In `PlayPopupShow` / `PlayPopupHide`, `backdrop` still animates even when `panel` is `null` (and vice versa).
- **Opposing-tween cancellation:** `PlayButtonPress`, `PlayButtonRelease`, `PlayPopupShow`, `PlayPopupHide`, `PlayTabSpring`, and `PlayProgressFill` call `Tween.StopAll(...)` before starting so rapid taps or show/hide flips never fight.
- **Exact `long` counter rolls:** If `fromValue == toValue`, `PlayCounterRoll` invokes `onValueChanged(toValue)` synchronously and returns `default`. Prefer the `UnityEngine.Object target` overload for MonoBehaviour HUD counters.

### Usage Examples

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

## Currency FX (`CurrencyFlyAnimation` & `CurrencyScatterAnimation`)

Both inherit from `CurrencyFxBase : MonoBehaviour`, which prewarms a pooled set of `UnityEngine.UI.Image` coins (`raycastTarget = false`) in `Awake()` and caps pool retention at `Mathf.Max(_coinCount * 2, 32)`.

### Shared Base Configuration (`CurrencyFxBase`)

| Group | Serialized Field | Default | Runtime Property / Method |
|---|---|---:|---|
| Layering | `_alwaysOnTop` | `true` | Routes coins to the shared overlay canvas (`CurrencyFxOverlay`). |
| Layering | `_overlaySortingOrder` | `32767` | Sorting order on `[PuzzleKit_CurrencyFx_OverlayCanvas]`. |
| Layering | `_finishWhenDisabled` | `false` | If `true`, active coins keep flying when this host is disabled (still cancelled on `OnDestroy`). |
| Visual | `_coinSprite`, `_coinTint`, `_coinSize`, `_container` | `null`, `white`, `(48, 48)`, `null` | `CoinSprite`, `CoinTint`, `CoinSize`; `_container` used only when `_alwaysOnTop == false`. |
| Burst | `_coinCount` | `12` (`15` on Scatter) | `CoinCount`, `ActiveCoinCount` (read-only). |
| Audio | `_burstClip` | `null` | Played via `IAudioService.PlaySfx` after `SetAudioService(IAudioService)`. |

### Overlay Layer (`CurrencyFxOverlay`)

When `_alwaysOnTop` is `true` (default), `CurrencyFxBase` resolves a persistent `DontDestroyOnLoad` `ScreenSpaceOverlay` canvas named `[PuzzleKit_CurrencyFx_OverlayCanvas]` through the internal `CurrencyFxOverlay` helper (also accessible via `CurrencyFxBase.GetOrCreateOverlayContainer(int sortingOrder = 32767)`). It copies the active scene's `CanvasScaler` settings (falling back to `1080x2340` `Expand`) and resets its static cache on `RuntimeInitializeLoadType.SubsystemRegistration` for disabled Domain Reload safety.

### `CurrencyFlyAnimation`

Bursts coins around a start point, pauses briefly, then flies them staggered into a target `RectTransform` (`_defaultTarget` or per-call `target`) with target punch scale and rising tick pitch.

- **Methods:**
  - `PlayFromTransform(Transform source, RectTransform target = null)` — uses `source.position` and resolves `source`'s root canvas camera (works for Screen Space Overlay, Screen Space Camera, and 3D world transforms).
  - `Play(Vector3 startPos, RectTransform target = null, bool isScreenPos = false)` — pass a world position (`isScreenPos: false`, converted via `Camera.main`) or screen pixel position (`isScreenPos: true`).
  - `PlayFromScreenCenter(RectTransform target = null)` — bursts from screen center.
  - `UniTask PlayAsync(Vector3 startPos, RectTransform target = null, bool isScreenPos = false, Transform sourceTransform = null, CancellationToken externalCt = default, Action onCoinArrived = null)` — awaitable variant supporting cancellation and a per-call arrival callback.
- **Events:** `OnCoinArrived`, `OnAllCoinsArrived`, `OnCoinTickPitch` (`Action<float>`, increments by `_coinPitchStep` up to `_maxCoinPitch`).
- **Audio clips:** `_burstClip` (on spawn), `_tickClip` (each coin arrival), `_completeClip` (all coins arrived). Wire audio once via `flyFx.SetAudioService(audioService)`.
- **Key Inspector tuning:** `_defaultTarget`, `_burstRadius` (`150`), `_burstDuration` (`0.35`), `_startFlyDelay` (`0.08`), `_flyDuration` (`0.55`), `_staggerInterval` (`0.03`), `_randomizeFlyOrder` (`true`), `_speedMultiplier` (`1.4`), `_targetPunchScale` (`0.14`), `_targetPunchDuration` (`0.18`).

### `CurrencyScatterAnimation`

Bursts coins radially outward, holds briefly, then shrinks them away in staggered order (useful for reward bursts with no HUD target).

- **Methods:**
  - `PlayFromTransform(Transform source)`
  - `Play(Vector3 startPos, bool isScreenPos = false)` — world position (`isScreenPos: false`) or screen pixel position (`isScreenPos: true`).
  - `PlayFromScreenCenter()`
  - `UniTask PlayAsync(Vector3 startPos, bool isScreenPos = false, Transform sourceTransform = null, CancellationToken externalCt = default)`
- **Events:** `OnCoinDisappeared`, `OnAllCoinsDisappeared`.
- **Key Inspector tuning:** `_coinCount` (`15`), `_scatterRadius` (`160`), `_scatterDuration` (`0.4`), `_delayBeforeShrink` (`0.6`), `_shrinkDuration` (`0.25`), `_shrinkStaggerInterval` (`0.02`).

### Usage Example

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

### Critical Placement Rule

> [!WARNING]
> **Keep `CurrencyFlyAnimation` and `CurrencyScatterAnimation` hosts outside popup roots that deactivate on claim.**
>
> 1. `PlayAsync` exits immediately if `!isActiveAndEnabled`.
> 2. By default (`_finishWhenDisabled = false`), `CurrencyFxBase.OnDisable()` cancels active plays and releases every in-flight coin back to the pool.
>
> Place FX hosts on an always-active parent (for example, directly under `ContentRoot` alongside your HUD, as `UILayoutBuilder` does in `MainMenuLayout.prefab`) **and/or** enable `_finishWhenDisabled = true` while keeping `_alwaysOnTop = true` so coins continue flying on the overlay canvas even if the host's parent canvas is disabled mid-flight.

---

[Wiki Home](Home.md) · [Core (`com.duktofn.puzzlekit-core`)](com.duktofn.puzzlekit-core.md) · [UI Layout (`com.duktofn.puzzlekit-ui-layout`)](com.duktofn.puzzlekit-ui-layout.md) · [Game Editor (`com.duktofn.puzzlekit-game-editor`)](com.duktofn.puzzlekit-game-editor.md)
