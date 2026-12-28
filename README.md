# PuzzleKit

[Đọc bản tiếng Việt ở đây](README_VN.md)

A mobile puzzle game template for Unity 6.7 LTS. It targets iOS and Android in portrait (`1080x2340`) and works with both 2D and 3D URP.

The idea is simple: you never edit the Core package. You install it, tune your numbers in the Game Editor, swap in your art and audio, and write only the gameplay that makes your game yours.

## Packages

> Full per-package usage guides and API references live in the [Package Wiki](docs/wiki/Home.md).

| Package | What it does | Needed? |
|---|---|---|
| `com.duktofn.puzzlekit-core` | The foundation: safe saves, Coin/Gem currencies, inventory and boosters, Daily/Weekly rewards that resist clock cheating, timed events and deals, audio, haptics, EN/VI localization, a popup queue, level updates from a CDN, analytics and a QA debug menu. | Yes |
| `com.duktofn.puzzlekit-game-feel` | Optional PrimeTween-powered UI animations, `UIGameFeelPreset` / `UIGameFeelPlayer`, and pooled currency fly and scatter FX (`CurrencyFlyAnimation`, `CurrencyScatterAnimation`). | Optional (requires PrimeTween) |
| `com.duktofn.puzzlekit-ui-layout` | Reusable portrait (`1080x2340`) casual puzzle UI layouts and views: Loading, extensible N-tab Main Menu (Shop placeholder / Home / Settings with `TMP_Dropdown` language picker + runtime `SetTabVisible`), Home scrollable popup rails + `HomePopupCoordinator` (`IHomePopup`), Daily/Weekly Login popup, Gameplay HUD + boosters, Easy/Hard/SuperHard level intros, Pause, and 2-phase Win/Lose popups, plus a 1-click prefab & preview scene builder (`Image`-only static labels). | Optional (requires Game Feel) |
| `com.duktofn.puzzlekit-game-editor` | An editor window (`Window > PuzzleKit > Game Editor`) for managing levels, shop prices, rewards, ad frequency and translations, playtesting, checking solvability and exporting to your CDN, all without opening code. | Recommended |
| `com.duktofn.puzzlekit-adapter-levelplay` | LevelPlay ads (Rewarded, Interstitial, Banner) and the ATT/GDPR consent prompts. | For ads |
| `com.duktofn.puzzlekit-adapter-unityiap` | In-app purchases through Unity IAP v5 on Google Play and the App Store, including Restore Purchases on iOS. | For IAP |
| `com.duktofn.puzzlekit-adapter-firebase` | Sends events to Firebase Analytics and crashes to Crashlytics. | For Firebase |

## Installation

You’ll need Unity `6000.7.0f1` with a URP template (2D or 3D), and Git installed so Unity can fetch packages from GitHub.

### 1. Edit `manifest.json`

Open `Packages/manifest.json` in your new project and add the packages you want under `dependencies`. Note that `scopedRegistries` and `com.kyrylokuzyk.primetween` are only required if you install `com.duktofn.puzzlekit-game-feel` (not required for `com.duktofn.puzzlekit-core`):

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

    "com.duktofn.puzzlekit-core": "https://github.com/duktofn/unity-puzzle-template.git?path=/Packages/com.duktofn.puzzlekit-core#v0.4.0",
    "com.duktofn.puzzlekit-game-feel": "https://github.com/duktofn/unity-puzzle-template.git?path=/Packages/com.duktofn.puzzlekit-game-feel#v0.4.0",
    "com.duktofn.puzzlekit-ui-layout": "https://github.com/duktofn/unity-puzzle-template.git?path=/Packages/com.duktofn.puzzlekit-ui-layout#com.duktofn.puzzlekit-ui-layout@0.2.0",
    "com.duktofn.puzzlekit-game-editor": "https://github.com/duktofn/unity-puzzle-template.git?path=/Packages/com.duktofn.puzzlekit-game-editor#v0.4.0",
    "com.duktofn.puzzlekit-adapter-levelplay": "https://github.com/duktofn/unity-puzzle-template.git?path=/Packages/com.duktofn.puzzlekit-adapter-levelplay#v0.4.0",
    "com.duktofn.puzzlekit-adapter-unityiap": "https://github.com/duktofn/unity-puzzle-template.git?path=/Packages/com.duktofn.puzzlekit-adapter-unityiap#v0.4.0",
    "com.duktofn.puzzlekit-adapter-firebase": "https://github.com/duktofn/unity-puzzle-template.git?path=/Packages/com.duktofn.puzzlekit-adapter-firebase#v0.4.0"
  }
}
```

Don’t need UI game-feel animations, ads, IAP or Firebase yet? Leave those lines out (if you omit `com.duktofn.puzzlekit-game-feel`, you can also omit `scopedRegistries` and `com.kyrylokuzyk.primetween`). The project still runs, using fake services in the Editor.

Save the file and go back to Unity. If it warns you about a scoped registry or an unofficial source, just close the dialog.

### 2. Install third-party SDKs

Only do this for the adapters you added.

- **LevelPlay:** in Package Manager, under Unity Registry, install `Ads Mediation` (`com.unity.services.levelplay`, `9.5.0` or newer).
- **Unity IAP:** in Unity Registry, install `In-App Purchasing` (`com.unity.purchasing`, `5.x`).
- **Firebase:**
  1. Download these from the [Google Unity package archive](https://developers.google.com/unity/archive) or the [Firebase Unity SDK releases](https://github.com/firebase/firebase-unity-sdk/releases), using matching Firebase versions (for example `14.3.0`):
     - `com.google.external-dependency-manager` (skip if LevelPlay already installed it)
     - `com.google.firebase.app-14.3.0.tgz`
     - `com.google.firebase.analytics-14.3.0.tgz`
     - `com.google.firebase.crashlytics-14.3.0.tgz`
  2. In Package Manager, choose **+ > Add package from tarball** and add them in that order.
  3. Drop `google-services.json` (Android) and `GoogleService-Info.plist` (iOS) from the Firebase Console into `Assets/`.

The Firebase adapter picks the SDK up automatically.

### 3. Check your setup

Open **Window > PuzzleKit > Setup & Dependency Validator** and click **Re-Validate**. `0 errors` means you’re good.

Then run **Tools > PuzzleKit > Apply Mobile URP Defaults** to get lightweight mobile graphics settings (HDR off, SRP Batcher on).

## Try the demo scene

The sample project includes a casual-style UI scene where you can feel all the animations.

1. Open the `Project/` folder in Unity.
2. Open `Assets/Starter/Scenes/UIGameFeelDemo.unity`. If it’s missing, rebuild it with **Tools > PuzzleKit > Build UI Game Feel Demo Scene**.
3. Set the Game View to a portrait phone ratio such as `1080x2340`, then press Play.

Things to try:

- **Home:** press **PLAY** to see the button squash, the progress bar fill and six coins fly to the HUD. **Popup Queue (x3)** opens Special Deal, Daily Reward and Notice in priority order. **Error Shake** shows the “not enough coins” feedback.
- **Shop:** trade 10 Gems for 500 Coins (the card shakes if you’re short), or try the Gem Pack, Remove Ads and Restore Purchases buttons. Purchases are simulated in the Editor.
- **Settings:** adjust Music and SFX, toggle haptics, and switch between English and Vietnamese on the fly.

Press `Esc` to close a popup or bring up the exit confirmation, like Android’s Back button. Press `F1` (on a phone, hold the top-left corner or tap with three fingers) for the debug menu: add currency, skip ahead in time, wipe the save, and view analytics logs and FPS/RAM.

## Everyday use

### Game Editor

Open **Window > PuzzleKit > Game Editor**.

The **Levels** tab is where you pick a level folder (say `Assets/Demo2D/Levels`), then add, duplicate, reorder, tag difficulty and edit boards. From there you can:

- **Validate** level data.
- **Check Solvable** or **Batch Solve All** to have a bot confirm levels can be beaten and report the minimum moves.
- **Playtest Level** to jump straight into the selected one.
- **Publish CDN Bundle** to export `levels_manifest.json`, `remote_config.json` and `levels/*.json`. Upload the folder to Cloudflare R2, S3 or GitHub Pages, and players get new levels without a store update.

The other tabs cover configuration:

- **Economy & Shop:** currency names, starting balances and `Gem → Coin` bundles.
- **Rewards:** turn Daily and Weekly rewards on or off separately, including streak recovery.
- **Events & Deals:** fixed UTC schedules or personal countdowns (for example, a 24-hour offer after Level 5).
- **Ads & IAP:** `minLevel`, `firstAdDelay`, `cooldownBetweenInterstitials`, `cooldownAfterRewarded`, store product IDs, and the Remove Ads mode (`DisableForcedAdsOnly` or `AdFreeWithRewardCaps`).
- **Localization:** the EN/VI table lives in `Assets/Starter/Localization/starter_localization.csv`, which you can also edit in Excel or Google Sheets.
- **Remote Config:** override currency prices, ad frequency and events remotely, published along with your levels.

### Look and feel

These assets are in `Assets/Starter/Configs/`:

- `UIGameFeelPreset.asset`: button squash, popup bounce, counter speed, error shake.
- `UIThemeConfig.asset`: colors, TextMeshPro font, button and frame art.
- `PopupPriorityConfig.asset`: the order of popups on the Home screen.
- `AudioConfig.asset`: music, click sounds and `PuzzleKitAudioMixer.mixer`.

For the mixer, expose the volume of the `Master`, `Music` and `SFX` groups and name them exactly `MasterVolume`, `MusicVolume` and `SfxVolume`.

### Builds

Everything is under **Tools > PuzzleKit > Build**.

- **Android Dev (.apk)** and **iOS Dev (Xcode)** are for internal testing and include the debug menu.
- **Android Release (.aab)** and **iOS Release (Xcode)** are for the stores. They strip the debug menu, bump `versionCode`/`buildNumber`, and refuse to build if real Ads or IAP services are missing.

## Further reading

- [New game checklist](docs/NEW_GAME_CHECKLIST.md)
- [Architecture spec](docs/TEMPLATE_SPEC.md)
- [Codebase index](codebase.md)

For working examples that don’t touch Core, see `Project/Assets/Demo2D` (2D Lights-Out with a solver) and `Project/Assets/Demo3D` (3D Stack-Sort with a solver).