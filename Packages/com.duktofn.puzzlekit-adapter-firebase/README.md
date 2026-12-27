# PuzzleKit Firebase Adapter (`com.duktofn.puzzlekit-adapter-firebase`)

Isolated Firebase SDK 14.x adapter implementing `IAnalyticsCollector` (`FirebaseAnalyticsCollector`), `ICrashReporter` (`FirebaseCrashReporter`), and `FirebaseBootstrap` (`FirebaseApp.CheckAndFixDependenciesAsync`).

Compiles automatically when Firebase UPM packages (`com.google.firebase.app`, `com.google.firebase.analytics`, `com.google.firebase.crashlytics` >= `12.0.0`) are installed, or when scripting define `PUZZLEKIT_FIREBASE` is added (for `.unitypackage` installs).

## Install via UPM Git URL

```json
"com.duktofn.puzzlekit-core": "https://github.com/duktofn/unity-puzzle-template.git?path=/Packages/com.duktofn.puzzlekit-core#v0.3.0",
"com.duktofn.puzzlekit-adapter-firebase": "https://github.com/duktofn/unity-puzzle-template.git?path=/Packages/com.duktofn.puzzlekit-adapter-firebase#v0.3.0"
```

## Installing Official Firebase Unity SDK (`14.3.0`)
Download the official `.tgz` tarballs from [Google Packages for Unity Archive](https://developers.google.com/unity/archive) or [Firebase Unity SDK Releases](https://github.com/firebase/firebase-unity-sdk/releases) and add them via **Window > Package Manager > + > Add package from tarball...** in order:
1. `com.google.external-dependency-manager` (skip if EDM4U is already installed via LevelPlay)
2. `com.google.firebase.app-14.3.0.tgz`
3. `com.google.firebase.analytics-14.3.0.tgz`
4. `com.google.firebase.crashlytics-14.3.0.tgz`

Then drop your `google-services.json` (Android) / `GoogleService-Info.plist` (iOS) into `Assets/`.
