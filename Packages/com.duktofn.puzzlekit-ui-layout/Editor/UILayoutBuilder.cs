using System;
using System.IO;
using PuzzleKit.Core;
using PuzzleKit.GameFeel;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityObject = UnityEngine.Object;

namespace PuzzleKit.UILayout.Editor
{
    public static class UILayoutBuilder
    {
        public const string DefaultOutputFolder = "Assets/Starter/UILayout";
        private const string DefaultGameFeelPresetPath = "Assets/Starter/Configs/UIGameFeelPreset.asset";
        private const float ReferenceWidth = 1080f;
        private const float ReferenceHeight = 2340f;
        private const float ContentMaxWidth = 1120f;

        private static readonly Color SkyBlue = new Color(0.26f, 0.67f, 0.96f, 1f);
        private static readonly Color SkyPatternTint = new Color(1f, 1f, 1f, 0.08f);
        private static readonly Color DeepNavy = new Color(0.11f, 0.17f, 0.30f, 1f);
        private static readonly Color DarkPill = new Color(0.13f, 0.20f, 0.34f, 0.94f);
        private static readonly Color CreamCard = new Color(0.99f, 0.96f, 0.90f, 1f);
        private static readonly Color WarmSurface = new Color(0.94f, 0.89f, 0.79f, 1f);
        private static readonly Color SunnyGold = new Color(1f, 0.78f, 0.18f, 1f);
        private static readonly Color EmeraldGreen = new Color(0.18f, 0.78f, 0.42f, 1f);
        private static readonly Color CoralRed = new Color(0.92f, 0.31f, 0.34f, 1f);
        private static readonly Color RoyalBlue = new Color(0.24f, 0.54f, 0.96f, 1f);
        private static readonly Color HardPurple = new Color(0.51f, 0.24f, 0.84f, 1f);
        private static readonly Color SuperHardOrange = new Color(0.96f, 0.39f, 0.14f, 1f);
        private static readonly Color AmethystGem = new Color(0.66f, 0.34f, 0.94f, 1f);
        private static readonly Color DimBackdrop = new Color(0.05f, 0.08f, 0.15f, 0.72f);
        private static readonly Color MutedSlate = new Color(0.55f, 0.62f, 0.74f, 1f);
        private static readonly Color LabelPlaceholderLight = new Color(1f, 1f, 1f, 0.88f);
        private static readonly Color LabelPlaceholderDark = new Color(0.20f, 0.26f, 0.38f, 0.92f);

        public readonly struct BuildResult
        {
            public BuildResult(
                string outputFolder,
                string roundedRectSpritePath,
                string roundedPillSpritePath,
                string circleSpritePath,
                string loadingScreenPrefabPath,
                string mainMenuPrefabPath,
                string gameplayHudPrefabPath,
                string previewScenePath)
            {
                OutputFolder = outputFolder;
                RoundedRectSpritePath = roundedRectSpritePath;
                RoundedPillSpritePath = roundedPillSpritePath;
                CircleSpritePath = circleSpritePath;
                LoadingScreenPrefabPath = loadingScreenPrefabPath;
                MainMenuPrefabPath = mainMenuPrefabPath;
                GameplayHudPrefabPath = gameplayHudPrefabPath;
                PreviewScenePath = previewScenePath;
            }

            public string OutputFolder { get; }
            public string RoundedRectSpritePath { get; }
            public string RoundedPillSpritePath { get; }
            public string CircleSpritePath { get; }
            public string LoadingScreenPrefabPath { get; }
            public string MainMenuPrefabPath { get; }
            public string GameplayHudPrefabPath { get; }
            public string PreviewScenePath { get; }
        }

        private readonly struct BuildAssets
        {
            public BuildAssets(Sprite roundedRect, Sprite roundedPill, Sprite circle, TMP_FontAsset font, UIGameFeelPreset preset)
            {
                RoundedRect = roundedRect;
                RoundedPill = roundedPill;
                Circle = circle;
                Font = font;
                Preset = preset;
            }

            public Sprite RoundedRect { get; }
            public Sprite RoundedPill { get; }
            public Sprite Circle { get; }
            public TMP_FontAsset Font { get; }
            public UIGameFeelPreset Preset { get; }
        }

        private struct AudioHapticsRefs
        {
            public Button SoundToggleButton;
            public Image SoundToggleIcon;
            public Slider SoundSlider;
            public Button MusicToggleButton;
            public Image MusicToggleIcon;
            public Slider MusicSlider;
            public Button HapticsToggleButton;
            public Image HapticsToggleIcon;
        }

        private struct PopupShellRefs
        {
            public GameObject OverlayRoot;
            public CanvasGroup BackdropCanvasGroup;
            public Button BackdropCloseButton;
            public RectTransform CardRect;
        }

        [MenuItem("Tools/PuzzleKit/UI Layout/Build UI Layout Prefabs & Preview Scene")]
        public static void BuildDefaultAssets()
        {
            BuildIntoFolder(DefaultOutputFolder, createPreviewScene: true);
        }

        public static BuildResult BuildIntoFolder(string outputAssetFolder, bool createPreviewScene = true)
        {
            string normalizedFolder = NormalizeAndValidateAssetFolder(outputAssetFolder);
            string spritesFolder = normalizedFolder + "/Sprites";
            string prefabsFolder = normalizedFolder + "/Prefabs";

            string roundedRectPath = spritesFolder + "/RoundedRect.png";
            string roundedPillPath = spritesFolder + "/RoundedPill.png";
            string circlePath = spritesFolder + "/Circle.png";

            Sprite roundedRect = EnsureProceduralSprite(roundedRectPath, 128, 24f, 28f);
            Sprite roundedPill = EnsureProceduralSprite(roundedPillPath, 128, 40f, 42f);
            Sprite circle = EnsureProceduralSprite(circlePath, 128, 62f, 0f);
            TMP_FontAsset font = ResolveDefaultFont();
            UIGameFeelPreset preset = AssetDatabase.LoadAssetAtPath<UIGameFeelPreset>(DefaultGameFeelPresetPath);

            var assets = new BuildAssets(roundedRect, roundedPill, circle, font, preset);

            string loadingPrefabPath = prefabsFolder + "/LoadingScreen.prefab";
            string mainMenuPrefabPath = prefabsFolder + "/MainMenuLayout.prefab";
            string gameplayHudPrefabPath = prefabsFolder + "/GameplayHudLayout.prefab";

            BuildAndSavePrefab(loadingPrefabPath, "LoadingScreen", (root, contentRoot) => PopulateLoadingScreen(root, contentRoot, assets));
            BuildAndSavePrefab(mainMenuPrefabPath, "MainMenuLayout", (root, contentRoot) => PopulateMainMenu(root, contentRoot, assets));
            BuildAndSavePrefab(gameplayHudPrefabPath, "GameplayHudLayout", (root, contentRoot) => PopulateGameplayHud(root, contentRoot, assets));

            string previewScenePath = string.Empty;
            if (createPreviewScene)
            {
                string candidateScenePath = normalizedFolder + "/UILayoutPreview.unity";
                if (BuildPreviewScene(candidateScenePath, loadingPrefabPath, mainMenuPrefabPath, gameplayHudPrefabPath))
                {
                    previewScenePath = candidateScenePath;
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            return new BuildResult(
                normalizedFolder,
                roundedRectPath,
                roundedPillPath,
                circlePath,
                loadingPrefabPath,
                mainMenuPrefabPath,
                gameplayHudPrefabPath,
                previewScenePath);
        }

        private static string NormalizeAndValidateAssetFolder(string outputAssetFolder)
        {
            if (string.IsNullOrWhiteSpace(outputAssetFolder))
            {
                throw new ArgumentException("Output asset folder must not be empty.", nameof(outputAssetFolder));
            }

            string normalized = outputAssetFolder.Replace('\\', '/').TrimEnd('/');
            bool startsWithAssets = string.Equals(normalized, "Assets", StringComparison.Ordinal) ||
                normalized.StartsWith("Assets/", StringComparison.Ordinal);
            if (!startsWithAssets)
            {
                throw new ArgumentException($"Output folder '{outputAssetFolder}' must reside under 'Assets/'.", nameof(outputAssetFolder));
            }

            char[] invalidChars = Path.GetInvalidFileNameChars();
            string[] segments = normalized.Split('/');
            for (int i = 0; i < segments.Length; i++)
            {
                string segment = segments[i];
                if (string.IsNullOrEmpty(segment) ||
                    segment.Trim().Length != segment.Length ||
                    segment == "." ||
                    segment == ".." ||
                    segment.IndexOfAny(invalidChars) >= 0)
                {
                    throw new ArgumentException($"Output folder '{outputAssetFolder}' contains an invalid path segment '{segment}'.", nameof(outputAssetFolder));
                }
            }

            string fullAssetsRoot = Path.GetFullPath(Application.dataPath)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string fullTarget = Path.GetFullPath(ToFullPath(normalized))
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            StringComparison comparison = Application.platform == RuntimePlatform.WindowsEditor
                ? StringComparison.OrdinalIgnoreCase
                : StringComparison.Ordinal;
            bool isInsideAssets = string.Equals(fullTarget, fullAssetsRoot, comparison) ||
                fullTarget.StartsWith(fullAssetsRoot + Path.DirectorySeparatorChar, comparison);
            if (!isInsideAssets)
            {
                throw new ArgumentException($"Output folder '{outputAssetFolder}' resolves outside 'Assets/'.", nameof(outputAssetFolder));
            }

            return normalized;
        }

        private static void BuildAndSavePrefab(string prefabAssetPath, string rootName, Action<GameObject, RectTransform> populate)
        {
            EnsureDirectoryForAssetPath(prefabAssetPath);
            GameObject root = CreateRootCanvas(rootName, out RectTransform contentRoot);
            try
            {
                populate(root, contentRoot);
                PrefabUtility.SaveAsPrefabAsset(root, prefabAssetPath, out bool success);
                if (!success)
                {
                    throw new IOException($"Failed to save prefab at '{prefabAssetPath}'.");
                }
            }
            finally
            {
                UnityObject.DestroyImmediate(root);
            }
        }

        private static bool BuildPreviewScene(
            string scenePath,
            string loadingPrefabPath,
            string mainMenuPrefabPath,
            string gameplayHudPrefabPath)
        {
            EnsureDirectoryForAssetPath(scenePath);
            bool useAdditive = !HasAnyUntitledScene() && !IsScenePathLoaded(scenePath);
            if (!useAdditive && !Application.isBatchMode && HasAnyDirtyScene())
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                {
                    return false;
                }

                useAdditive = !HasAnyUntitledScene() && !IsScenePathLoaded(scenePath);
            }

            Scene previousActiveScene = SceneManager.GetActiveScene();
            Scene scene = EditorSceneManager.NewScene(
                NewSceneSetup.EmptyScene,
                useAdditive ? NewSceneMode.Additive : NewSceneMode.Single);
            try
            {
                SceneManager.SetActiveScene(scene);

                var cameraGo = new GameObject("Main Camera");
                cameraGo.tag = "MainCamera";
                Camera cam = cameraGo.AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = DeepNavy;
                cam.orthographic = true;
                cameraGo.AddComponent<AudioListener>();

                var eventSystemGo = new GameObject("EventSystem");
                eventSystemGo.AddComponent<EventSystem>();
                eventSystemGo.AddComponent<InputSystemUIInputModule>();

                InstantiatePreviewPrefab(loadingPrefabPath, scene, active: false);
                InstantiatePreviewPrefab(mainMenuPrefabPath, scene, active: true);
                InstantiatePreviewPrefab(gameplayHudPrefabPath, scene, active: false);

                if (!EditorSceneManager.SaveScene(scene, scenePath))
                {
                    throw new IOException($"Failed to save preview scene at '{scenePath}'.");
                }

                return true;
            }
            finally
            {
                if (useAdditive)
                {
                    if (previousActiveScene.IsValid() && previousActiveScene.isLoaded)
                    {
                        SceneManager.SetActiveScene(previousActiveScene);
                    }

                    EditorSceneManager.CloseScene(scene, removeScene: true);
                }
            }
        }

        private static bool HasAnyUntitledScene()
        {
            int count = SceneManager.sceneCount;
            for (int i = 0; i < count; i++)
            {
                Scene loaded = SceneManager.GetSceneAt(i);
                if (loaded.IsValid() && string.IsNullOrEmpty(loaded.path))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool HasAnyDirtyScene()
        {
            int count = SceneManager.sceneCount;
            for (int i = 0; i < count; i++)
            {
                Scene loaded = SceneManager.GetSceneAt(i);
                if (loaded.IsValid() && loaded.isDirty)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsScenePathLoaded(string scenePath)
        {
            int count = SceneManager.sceneCount;
            for (int i = 0; i < count; i++)
            {
                Scene loaded = SceneManager.GetSceneAt(i);
                if (loaded.IsValid() && string.Equals(loaded.path, scenePath, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static void InstantiatePreviewPrefab(string prefabPath, Scene scene, bool active)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (prefab == null)
            {
                throw new InvalidOperationException($"Prefab could not be loaded from '{prefabPath}'.");
            }

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            instance.SetActive(active);
        }

        private static void PopulateLoadingScreen(GameObject root, RectTransform contentRoot, BuildAssets assets)
        {
            LoadingScreenView view = root.AddComponent<LoadingScreenView>();

            RectTransform backdrop = CreateFullStretch("Backdrop", root.transform);
            backdrop.SetAsFirstSibling();
            AddImage(backdrop, null, SkyBlue, Image.Type.Simple, raycastTarget: true);

            RectTransform pattern = CreateFullStretch("PatternOverlay", backdrop);
            AddImage(pattern, assets.RoundedRect, SkyPatternTint, Image.Type.Sliced, raycastTarget: false);

            RectTransform logoRect = CreateAnchored("LogoImage", contentRoot, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(680f, 360f), new Vector2(0f, -220f));
            AddImage(logoRect, assets.RoundedRect, CreamCard, Image.Type.Sliced, raycastTarget: false);

            RectTransform progressCanvas = CreateAnchored("ProgressCanvas", contentRoot, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(780f, 180f), new Vector2(0f, 220f));
            progressCanvas.gameObject.AddComponent<Canvas>();

            RectTransform labelRect = CreateAnchored("LoadingLabelImage", progressCanvas, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(280f, 44f), new Vector2(0f, -8f));
            AddImage(labelRect, assets.RoundedPill, LabelPlaceholderLight, Image.Type.Sliced, raycastTarget: false);

            RectTransform trackRect = CreateAnchored("ProgressTrack", progressCanvas, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(720f, 64f), new Vector2(0f, 24f));
            AddImage(trackRect, assets.RoundedPill, DarkPill, Image.Type.Sliced, raycastTarget: false);

            RectTransform fillRect = CreateInsetStretch("ProgressFillImage", trackRect, 6f, 6f, 6f, 6f);
            Image fillImage = AddImage(fillRect, assets.RoundedPill, SunnyGold, Image.Type.Filled, raycastTarget: false);
            fillImage.fillMethod = Image.FillMethod.Horizontal;
            fillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
            fillImage.fillAmount = 0.2f;

            RectTransform percentRect = CreateFullStretch("PercentText", trackRect);
            TMP_Text percentText = CreateDynamicText(percentRect, assets.Font, "20%", 34f, Color.white, TextAlignmentOptions.Center);

            SerializedObject so = new SerializedObject(view);
            SetObjectRef(so, "_progressFillImage", fillImage);
            SetObjectRef(so, "_percentText", percentText);
            SetObjectRef(so, "_gameFeelPreset", assets.Preset);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void PopulateMainMenu(GameObject root, RectTransform contentRoot, BuildAssets assets)
        {
            RectTransform backdrop = CreateFullStretch("Backdrop", root.transform);
            backdrop.SetAsFirstSibling();
            AddImage(backdrop, null, SkyBlue, Image.Type.Simple, raycastTarget: false);

            BuildTopHudBar(contentRoot, assets, out RectTransform coinPillRect, out RectTransform secondaryPillRect);

            RectTransform tabViewport = CreateRect("TabViewport", contentRoot);
            tabViewport.anchorMin = Vector2.zero;
            tabViewport.anchorMax = Vector2.one;
            tabViewport.offsetMin = new Vector2(0f, 196f);
            tabViewport.offsetMax = new Vector2(0f, -200f);
            tabViewport.gameObject.AddComponent<RectMask2D>();
            MainMenuNavigationView navView = tabViewport.gameObject.AddComponent<MainMenuNavigationView>();

            RectTransform shopPanel = CreateTabPanel("ShopPanel", tabViewport, -ReferenceWidth);
            RectTransform homePanel = CreateTabPanel("HomePanel", tabViewport, 0f);
            RectTransform settingsPanel = CreateTabPanel("SettingsPanel", tabViewport, ReferenceWidth);

            HomeScreenView homeView = BuildHomePanelContents(homePanel, assets);
            BuildSettingsPanelContents(settingsPanel, assets);

            MainMenuNavigationView.TabEntry[] tabs = BuildBottomTabBar(contentRoot, assets, shopPanel, homePanel, settingsPanel);

            SerializedObject navSo = new SerializedObject(navView);
            SerializedProperty tabsProp = RequireProperty(navSo, "_tabs");
            tabsProp.arraySize = tabs.Length;
            for (int i = 0; i < tabs.Length; i++)
            {
                BindTabEntry(tabsProp.GetArrayElementAtIndex(i), tabs[i]);
            }

            SetString(navSo, "_defaultTabId", MainMenuNavigationView.HomeTabId);
            SetObjectRef(navSo, "_gameFeelPreset", assets.Preset);
            navSo.ApplyModifiedPropertiesWithoutUndo();

            CurrencyFlyAnimation coinFlyFx = CreateCurrencyFlyFx("CoinFlyFx", contentRoot, assets.Circle, SunnyGold, coinPillRect);
            CurrencyFlyAnimation gemFlyFx = CreateCurrencyFlyFx("GemFlyFx", contentRoot, assets.Circle, AmethystGem, secondaryPillRect);

            DailyWeeklyLoginPopupView loginPopup = BuildLoginPopup(root.transform, assets, coinFlyFx, gemFlyFx, coinPillRect, secondaryPillRect);

            HomePopupCoordinator popupCoordinator = contentRoot.gameObject.AddComponent<HomePopupCoordinator>();
            SerializedObject coordinatorSo = new SerializedObject(popupCoordinator);
            SetObjectRef(coordinatorSo, "_homeScreenView", homeView);
            SetObjectRef(coordinatorSo, "_navigationView", navView);
            SetString(coordinatorSo, "_homeTabId", MainMenuNavigationView.HomeTabId);
            SerializedProperty initialPopupsProp = RequireProperty(coordinatorSo, "_initialPopups");
            initialPopupsProp.arraySize = 1;
            initialPopupsProp.GetArrayElementAtIndex(0).objectReferenceValue = loginPopup;
            coordinatorSo.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildTopHudBar(
            Transform contentRoot,
            BuildAssets assets,
            out RectTransform coinPillRect,
            out RectTransform secondaryPillRect)
        {
            RectTransform hudRoot = CreateAnchored("TopHudCanvas", contentRoot, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 196f), Vector2.zero);
            hudRoot.gameObject.AddComponent<Canvas>();
            hudRoot.gameObject.AddComponent<GraphicRaycaster>();
            TopHudBarView view = hudRoot.gameObject.AddComponent<TopHudBarView>();

            RectTransform avatarRect = CreateAnchored("ProfileAvatarButton", hudRoot, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(164f, 164f), new Vector2(28f, 0f));
            Button profileButton = CreateButtonWithVisual(avatarRect, assets.Circle, CreamCard, Image.Type.Simple);
            RectTransform avatarIcon = CreateInsetStretch("AvatarIcon", avatarRect, 18f, 18f, 18f, 18f);
            AddImage(avatarIcon, assets.Circle, RoyalBlue, Image.Type.Simple, raycastTarget: false);

            RectTransform pillsRow = CreateRect("CurrencyPillsRow", hudRoot);
            pillsRow.anchorMin = new Vector2(0f, 0.5f);
            pillsRow.anchorMax = new Vector2(1f, 0.5f);
            pillsRow.pivot = new Vector2(0.5f, 0.5f);
            pillsRow.offsetMin = new Vector2(216f, -44f);
            pillsRow.offsetMax = new Vector2(-28f, 44f);
            HorizontalLayoutGroup row = pillsRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.spacing = 20f;
            row.childAlignment = TextAnchor.MiddleRight;
            row.childControlWidth = true;
            row.childControlHeight = true;
            row.childForceExpandWidth = true;
            row.childForceExpandHeight = true;

            TMP_Text coinText = CreateCurrencyPill("CoinPill", pillsRow, assets, SunnyGold, "1000", out coinPillRect, out Button addCoinButton);
            TMP_Text secondaryText = CreateCurrencyPill("SecondaryPill", pillsRow, assets, AmethystGem, "50", out secondaryPillRect, out Button addSecondaryButton);

            SerializedObject so = new SerializedObject(view);
            SetObjectRef(so, "_profileButton", profileButton);
            SetObjectRef(so, "_coinPillRect", coinPillRect);
            SetObjectRef(so, "_coinText", coinText);
            SetObjectRef(so, "_addCoinButton", addCoinButton);
            SetObjectRef(so, "_secondaryPillRect", secondaryPillRect);
            SetObjectRef(so, "_secondaryText", secondaryText);
            SetObjectRef(so, "_addSecondaryButton", addSecondaryButton);
            SetObjectRef(so, "_gameFeelPreset", assets.Preset);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static TMP_Text CreateCurrencyPill(
            string name,
            Transform parent,
            BuildAssets assets,
            Color iconColor,
            string initialValue,
            out RectTransform pillRect,
            out Button addButton)
        {
            pillRect = CreateRect(name, parent);
            AddImage(pillRect, assets.RoundedPill, DarkPill, Image.Type.Sliced, raycastTarget: false);

            RectTransform iconRect = CreateAnchored("IconImage", pillRect, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(56f, 56f), new Vector2(14f, 0f));
            AddImage(iconRect, assets.Circle, iconColor, Image.Type.Simple, raycastTarget: false);

            RectTransform textRect = CreateRect("ValueText", pillRect);
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(80f, 8f);
            textRect.offsetMax = new Vector2(-72f, -8f);
            TMP_Text valueText = CreateDynamicText(textRect, assets.Font, initialValue, 36f, Color.white, TextAlignmentOptions.MidlineLeft);

            RectTransform addRect = CreateAnchored("AddButton", pillRect, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(58f, 58f), new Vector2(-12f, 0f));
            addButton = CreateButtonWithVisual(addRect, assets.Circle, EmeraldGreen, Image.Type.Simple);
            CreatePlusIcon("PlusIconImage", addRect, assets.RoundedPill, Color.white, 26f, 6f);

            return valueText;
        }

        private static RectTransform CreateTabPanel(string name, Transform parent, float initialX)
        {
            RectTransform panel = CreateFullStretch(name, parent);
            panel.anchoredPosition = new Vector2(initialX, 0f);
            panel.gameObject.AddComponent<Canvas>();
            panel.gameObject.AddComponent<GraphicRaycaster>();
            return panel;
        }

        private static HomeScreenView BuildHomePanelContents(RectTransform homePanel, BuildAssets assets)
        {
            HomeScreenView view = homePanel.gameObject.AddComponent<HomeScreenView>();

            RectTransform heroRect = CreateAnchored("HeroArtImage", homePanel, new Vector2(0.5f, 0.58f), new Vector2(0.5f, 0.58f), new Vector2(0.5f, 0.5f), new Vector2(640f, 640f), Vector2.zero);
            AddImage(heroRect, assets.RoundedRect, CreamCard, Image.Type.Sliced, raycastTarget: false);

            ScrollRect leftRailScrollRect = CreateHomeSideRail(
                "LeftSideRail",
                homePanel,
                new Vector2(0f, 0f),
                new Vector2(0f, 1f),
                new Vector2(22f, 304f),
                new Vector2(210f, -24f),
                out RectTransform leftContent);

            Button loginButton = CreateHomeSideButton("LoginPopupButton", "LoginLabelImage", leftContent, assets, SunnyGold, out RectTransform loginRect);
            RectTransform badgeRect = CreateAnchored("LoginBadge", loginRect, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(36f, 36f), new Vector2(-8f, -8f));
            AddImage(badgeRect, assets.Circle, CoralRed, Image.Type.Simple, raycastTarget: false);
            badgeRect.gameObject.SetActive(false);

            Button starterPackButton = CreateHomeSideButton("StarterPackButton", "StarterPackLabelImage", leftContent, assets, AmethystGem, out _);

            ScrollRect rightRailScrollRect = CreateHomeSideRail(
                "RightSideRail",
                homePanel,
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(-210f, 304f),
                new Vector2(-22f, -24f),
                out RectTransform rightContent);

            Button noAdsButton = CreateHomeSideButton("NoAdsButton", "NoAdsLabelImage", rightContent, assets, CoralRed, out _);

            RectTransform playRect = CreateAnchored("PlayLevelButton", homePanel, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(540f, 168f), new Vector2(0f, 110f));
            Button playButton = CreateButtonWithVisual(playRect, assets.RoundedPill, EmeraldGreen, Image.Type.Sliced);
            RectTransform playTextRect = CreateFullStretch("PlayLevelText", playRect);
            TMP_Text playLevelText = CreateDynamicText(playTextRect, assets.Font, "Level 1", 56f, Color.white, TextAlignmentOptions.Center);

            HomePopupButtonSlot[] popupSlots =
            {
                new HomePopupButtonSlot
                {
                    PopupId = HomePopupIds.LoginRewards,
                    Button = loginButton,
                    BadgeRoot = badgeRect,
                    VisibleByDefault = true
                },
                new HomePopupButtonSlot
                {
                    PopupId = HomePopupIds.StarterPack,
                    Button = starterPackButton,
                    BadgeRoot = null,
                    VisibleByDefault = true
                },
                new HomePopupButtonSlot
                {
                    PopupId = HomePopupIds.NoAds,
                    Button = noAdsButton,
                    BadgeRoot = null,
                    VisibleByDefault = true
                }
            };

            SerializedObject so = new SerializedObject(view);
            SerializedProperty popupButtonsProp = RequireProperty(so, "_popupButtons");
            popupButtonsProp.arraySize = popupSlots.Length;
            for (int i = 0; i < popupSlots.Length; i++)
            {
                BindHomePopupButtonSlot(popupButtonsProp.GetArrayElementAtIndex(i), popupSlots[i]);
            }

            SetObjectRef(so, "_leftRailScrollRect", leftRailScrollRect);
            SetObjectRef(so, "_rightRailScrollRect", rightRailScrollRect);
            SetObjectRef(so, "_playButton", playButton);
            SetObjectRef(so, "_playButtonRect", playRect);
            SetObjectRef(so, "_playLevelText", playLevelText);
            SetString(so, "_levelTextFormat", "Level {0}");
            so.ApplyModifiedPropertiesWithoutUndo();
            return view;
        }

        private static ScrollRect CreateHomeSideRail(
            string name,
            Transform parent,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 offsetMin,
            Vector2 offsetMax,
            out RectTransform contentRect)
        {
            RectTransform railRect = CreateRect(name, parent);
            railRect.anchorMin = anchorMin;
            railRect.anchorMax = anchorMax;
            railRect.offsetMin = offsetMin;
            railRect.offsetMax = offsetMax;

            ScrollRect scrollRect = railRect.gameObject.AddComponent<ScrollRect>();
            scrollRect.horizontal = false;
            scrollRect.vertical = false;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;
            scrollRect.scrollSensitivity = 25f;

            RectTransform viewportRect = CreateFullStretch("Viewport", railRect);
            Image viewportHitArea = AddImage(viewportRect, null, Color.clear, Image.Type.Simple, raycastTarget: true);
            viewportHitArea.canvasRenderer.cullTransparentMesh = true;
            viewportRect.gameObject.AddComponent<RectMask2D>();

            contentRect = CreateAnchored("Content", viewportRect, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, Vector2.zero);
            VerticalLayoutGroup layout = contentRect.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(0, 0, 14, 14);
            layout.spacing = 24f;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            ContentSizeFitter fitter = contentRect.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scrollRect.viewport = viewportRect;
            scrollRect.content = contentRect;
            return scrollRect;
        }

        private static void BindHomePopupButtonSlot(SerializedProperty prop, HomePopupButtonSlot slot)
        {
            RequireRelativeProperty(prop, "PopupId").stringValue = slot.PopupId;
            RequireRelativeProperty(prop, "Button").objectReferenceValue = slot.Button;
            RequireRelativeProperty(prop, "BadgeRoot").objectReferenceValue = slot.BadgeRoot;
            RequireRelativeProperty(prop, "VisibleByDefault").boolValue = slot.VisibleByDefault;
        }

        private static Button CreateHomeSideButton(
            string name,
            string labelImageName,
            Transform parent,
            BuildAssets assets,
            Color tint,
            out RectTransform buttonRect)
        {
            buttonRect = CreateRect(name, parent);
            buttonRect.sizeDelta = new Vector2(160f, 160f);
            Button button = CreateButtonWithVisual(buttonRect, assets.RoundedRect, tint, Image.Type.Sliced);

            RectTransform iconRect = CreateAnchored("IconImage", buttonRect, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(72f, 72f), new Vector2(0f, -18f));
            AddImage(iconRect, assets.Circle, Color.white, Image.Type.Simple, raycastTarget: false);

            RectTransform labelRect = CreateAnchored(labelImageName, buttonRect, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(124f, 34f), new Vector2(0f, 16f));
            AddImage(labelRect, assets.RoundedPill, LabelPlaceholderLight, Image.Type.Sliced, raycastTarget: false);

            return button;
        }

        private static void BuildSettingsPanelContents(RectTransform settingsPanel, BuildAssets assets)
        {
            SettingsTabView view = settingsPanel.gameObject.AddComponent<SettingsTabView>();

            RectTransform card = CreateAnchored("SettingsCard", settingsPanel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(940f, 1260f), Vector2.zero);
            AddImage(card, assets.RoundedRect, CreamCard, Image.Type.Sliced, raycastTarget: false);

            VerticalLayoutGroup layout = card.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(48, 48, 56, 56);
            layout.spacing = 36f;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            CreateStaticLabelHeader("SettingsTitleImage", card, assets.RoundedPill, DeepNavy, 420f, 72f);

            AudioHapticsRefs audioRefs = BuildAudioHapticsControls(card, assets);

            RectTransform languageRow = CreateLayoutBox("LanguageRow", card, 112f);
            RectTransform langLabel = CreateAnchored("LanguageLabelImage", languageRow, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(240f, 48f), new Vector2(20f, 0f));
            AddImage(langLabel, assets.RoundedPill, LabelPlaceholderDark, Image.Type.Sliced, raycastTarget: false);

            TMP_Dropdown languageDropdown = CreateLanguageDropdown("LanguageDropdown", languageRow, assets);

            RectTransform privacyRect = CreateLayoutBox("PrivacyButton", card, 112f);
            Button privacyButton = CreateButtonWithVisual(privacyRect, assets.RoundedPill, RoyalBlue, Image.Type.Sliced);
            RectTransform privacyLabel = CreateAnchored("PrivacyLabelImage", privacyRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(320f, 44f), Vector2.zero);
            AddImage(privacyLabel, assets.RoundedPill, LabelPlaceholderLight, Image.Type.Sliced, raycastTarget: false);

            SerializedObject so = new SerializedObject(view);
            BindAudioHaptics(so, audioRefs, assets);
            SetObjectRef(so, "_languageDropdown", languageDropdown);
            SetObjectRef(so, "_privacyButton", privacyButton);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BindAudioHaptics(SerializedObject so, AudioHapticsRefs audioRefs, BuildAssets assets)
        {
            SetObjectRef(so, "_soundToggleButton", audioRefs.SoundToggleButton);
            SetObjectRef(so, "_soundToggleIcon", audioRefs.SoundToggleIcon);
            SetObjectRef(so, "_soundSlider", audioRefs.SoundSlider);
            SetObjectRef(so, "_musicToggleButton", audioRefs.MusicToggleButton);
            SetObjectRef(so, "_musicToggleIcon", audioRefs.MusicToggleIcon);
            SetObjectRef(so, "_musicSlider", audioRefs.MusicSlider);
            SetObjectRef(so, "_hapticsToggleButton", audioRefs.HapticsToggleButton);
            SetObjectRef(so, "_hapticsToggleIcon", audioRefs.HapticsToggleIcon);
            SetObjectRef(so, "_toggleOnSprite", assets.RoundedPill);
            SetObjectRef(so, "_toggleOffSprite", assets.RoundedRect);
        }

        private static AudioHapticsRefs BuildAudioHapticsControls(Transform parent, BuildAssets assets)
        {
            var refs = new AudioHapticsRefs();
            BuildAudioSliderRow("SoundRow", "SoundLabelImage", parent, assets, out refs.SoundToggleButton, out refs.SoundToggleIcon, out refs.SoundSlider);
            BuildAudioSliderRow("MusicRow", "MusicLabelImage", parent, assets, out refs.MusicToggleButton, out refs.MusicToggleIcon, out refs.MusicSlider);
            BuildHapticsRow("HapticsRow", "HapticsLabelImage", parent, assets, out refs.HapticsToggleButton, out refs.HapticsToggleIcon);
            return refs;
        }

        private static void BuildAudioSliderRow(
            string rowName,
            string labelImageName,
            Transform parent,
            BuildAssets assets,
            out Button toggleButton,
            out Image toggleIcon,
            out Slider slider)
        {
            RectTransform row = CreateLayoutBox(rowName, parent, 112f);

            RectTransform labelRect = CreateAnchored(labelImageName, row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(180f, 44f), new Vector2(20f, 0f));
            AddImage(labelRect, assets.RoundedPill, LabelPlaceholderDark, Image.Type.Sliced, raycastTarget: false);

            RectTransform toggleRect = CreateAnchored("ToggleButton", row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(96f, 64f), new Vector2(220f, 0f));
            toggleButton = CreateButtonWithVisual(toggleRect, assets.RoundedPill, EmeraldGreen, Image.Type.Sliced);
            toggleIcon = toggleRect.GetComponent<Image>();

            RectTransform sliderRect = CreateRect("VolumeSlider", row);
            sliderRect.anchorMin = new Vector2(0f, 0.5f);
            sliderRect.anchorMax = new Vector2(1f, 0.5f);
            sliderRect.pivot = new Vector2(0.5f, 0.5f);
            sliderRect.offsetMin = new Vector2(344f, -24f);
            sliderRect.offsetMax = new Vector2(-24f, 24f);
            slider = CreateSlider(sliderRect, assets);
        }

        private static void BuildHapticsRow(
            string rowName,
            string labelImageName,
            Transform parent,
            BuildAssets assets,
            out Button toggleButton,
            out Image toggleIcon)
        {
            RectTransform row = CreateLayoutBox(rowName, parent, 112f);

            RectTransform labelRect = CreateAnchored(labelImageName, row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(220f, 44f), new Vector2(20f, 0f));
            AddImage(labelRect, assets.RoundedPill, LabelPlaceholderDark, Image.Type.Sliced, raycastTarget: false);

            RectTransform toggleRect = CreateAnchored("ToggleButton", row, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(128f, 68f), new Vector2(-24f, 0f));
            toggleButton = CreateButtonWithVisual(toggleRect, assets.RoundedPill, EmeraldGreen, Image.Type.Sliced);
            toggleIcon = toggleRect.GetComponent<Image>();
        }

        private static Slider CreateSlider(RectTransform sliderRect, BuildAssets assets)
        {
            Slider slider = sliderRect.gameObject.AddComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = 1f;

            RectTransform bgRect = CreateAnchored("Background", sliderRect, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 22f), Vector2.zero);
            AddImage(bgRect, assets.RoundedPill, MutedSlate, Image.Type.Sliced, raycastTarget: true);

            RectTransform fillArea = CreateAnchored("FillArea", sliderRect, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-12f, 22f), Vector2.zero);
            RectTransform fillRect = CreateFullStretch("Fill", fillArea);
            AddImage(fillRect, assets.RoundedPill, SunnyGold, Image.Type.Sliced, raycastTarget: false);

            RectTransform handleArea = CreateInsetStretch("HandleSlideArea", sliderRect, 20f, 0f, 20f, 0f);
            RectTransform handleRect = CreateAnchored("Handle", handleArea, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(44f, 44f), Vector2.zero);
            Image handleImage = AddImage(handleRect, assets.Circle, Color.white, Image.Type.Simple, raycastTarget: true);

            slider.fillRect = fillRect;
            slider.handleRect = handleRect;
            slider.targetGraphic = handleImage;
            return slider;
        }

        private static TMP_Dropdown CreateLanguageDropdown(string name, Transform parent, BuildAssets assets)
        {
            RectTransform dropdownRect = CreateRect(name, parent);
            dropdownRect.anchorMin = new Vector2(0f, 0.5f);
            dropdownRect.anchorMax = new Vector2(1f, 0.5f);
            dropdownRect.pivot = new Vector2(0.5f, 0.5f);
            dropdownRect.offsetMin = new Vector2(288f, -40f);
            dropdownRect.offsetMax = new Vector2(-24f, 40f);

            Image bgImage = AddImage(dropdownRect, assets.RoundedPill, Color.white, Image.Type.Sliced, raycastTarget: true);
            TMP_Dropdown dropdown = dropdownRect.gameObject.AddComponent<TMP_Dropdown>();
            dropdown.targetGraphic = bgImage;

            RectTransform captionRect = CreateInsetStretch("CaptionText", dropdownRect, 28f, 8f, 72f, 8f);
            TMP_Text captionText = CreateDynamicText(captionRect, assets.Font, "English", 34f, DeepNavy, TextAlignmentOptions.MidlineLeft);

            RectTransform arrowRect = CreateAnchored("ArrowImage", dropdownRect, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(36f, 36f), new Vector2(-22f, 0f));
            AddImage(arrowRect, assets.Circle, MutedSlate, Image.Type.Simple, raycastTarget: false);

            RectTransform templateRect = CreateAnchored("Template", dropdownRect, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 1f), new Vector2(0f, 320f), new Vector2(0f, -6f));
            AddImage(templateRect, assets.RoundedRect, Color.white, Image.Type.Sliced, raycastTarget: true);
            ScrollRect scrollRect = templateRect.gameObject.AddComponent<ScrollRect>();
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;

            RectTransform viewportRect = CreateFullStretch("Viewport", templateRect);
            viewportRect.gameObject.AddComponent<RectMask2D>();

            RectTransform contentRect = CreateAnchored("Content", viewportRect, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 80f), Vector2.zero);

            RectTransform itemRect = CreateAnchored("Item", contentRect, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 72f), Vector2.zero);
            Toggle itemToggle = itemRect.gameObject.AddComponent<Toggle>();

            RectTransform itemBgRect = CreateFullStretch("ItemBackground", itemRect);
            Image itemBgImg = AddImage(itemBgRect, assets.RoundedRect, WarmSurface, Image.Type.Sliced, raycastTarget: true);

            RectTransform itemCheckRect = CreateAnchored("ItemCheckmark", itemRect, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(28f, 28f), new Vector2(20f, 0f));
            Image itemCheckImg = AddImage(itemCheckRect, assets.Circle, EmeraldGreen, Image.Type.Simple, raycastTarget: false);

            RectTransform itemTextRect = CreateInsetStretch("ItemText", itemRect, 64f, 6f, 20f, 6f);
            TMP_Text itemText = CreateDynamicText(itemTextRect, assets.Font, "English", 32f, DeepNavy, TextAlignmentOptions.MidlineLeft);

            itemToggle.targetGraphic = itemBgImg;
            itemToggle.graphic = itemCheckImg;
            itemToggle.isOn = true;

            scrollRect.viewport = viewportRect;
            scrollRect.content = contentRect;

            dropdown.template = templateRect;
            dropdown.captionText = captionText;
            dropdown.itemText = itemText;
            dropdown.options.Clear();
            dropdown.options.Add(new TMP_Dropdown.OptionData("English"));

            templateRect.gameObject.SetActive(false);
            return dropdown;
        }

        private static MainMenuNavigationView.TabEntry[] BuildBottomTabBar(
            Transform contentRoot,
            BuildAssets assets,
            RectTransform shopPanel,
            RectTransform homePanel,
            RectTransform settingsPanel)
        {
            RectTransform barRoot = CreateAnchored("BottomTabBar", contentRoot, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 196f), Vector2.zero);
            barRoot.gameObject.AddComponent<Canvas>();
            barRoot.gameObject.AddComponent<GraphicRaycaster>();
            AddImage(barRoot, assets.RoundedRect, DeepNavy, Image.Type.Sliced, raycastTarget: true);

            HorizontalLayoutGroup row = barRoot.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.padding = new RectOffset(36, 36, 20, 24);
            row.spacing = 24f;
            row.childAlignment = TextAnchor.MiddleCenter;
            row.childControlWidth = true;
            row.childControlHeight = true;
            row.childForceExpandWidth = true;
            row.childForceExpandHeight = true;

            return new[]
            {
                CreateBottomTabEntry("ShopTab", "AwningIconImage", barRoot, assets, MainMenuNavigationView.ShopTabId, shopPanel, isDefaultActive: false),
                CreateBottomTabEntry("HomeTab", "HouseIconImage", barRoot, assets, MainMenuNavigationView.HomeTabId, homePanel, isDefaultActive: true),
                CreateBottomTabEntry("SettingsTab", "GearIconImage", barRoot, assets, MainMenuNavigationView.SettingsTabId, settingsPanel, isDefaultActive: false)
            };
        }

        private static MainMenuNavigationView.TabEntry CreateBottomTabEntry(
            string name,
            string iconName,
            Transform parent,
            BuildAssets assets,
            string tabId,
            RectTransform panelRoot,
            bool isDefaultActive)
        {
            RectTransform slotRoot = CreateRect(name, parent);
            Button button = CreateButtonWithVisual(slotRoot, assets.RoundedPill, new Color(1f, 1f, 1f, 0.08f), Image.Type.Sliced);

            RectTransform indicator = CreateInsetStretch("ActiveIndicator", slotRoot, 8f, 6f, 8f, -12f);
            AddImage(indicator, assets.RoundedPill, SunnyGold, Image.Type.Sliced, raycastTarget: false);
            indicator.gameObject.SetActive(isDefaultActive);

            RectTransform iconRect = CreateAnchored(iconName, slotRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(76f, 76f), Vector2.zero);
            AddImage(iconRect, assets.Circle, Color.white, Image.Type.Simple, raycastTarget: false);

            return new MainMenuNavigationView.TabEntry
            {
                Id = tabId,
                Button = button,
                Root = slotRoot,
                IconRect = iconRect,
                ActiveIndicator = indicator.gameObject,
                PanelRoot = panelRoot,
                VisibleByDefault = true
            };
        }

        private static void BindTabEntry(SerializedProperty prop, MainMenuNavigationView.TabEntry entry)
        {
            RequireRelativeProperty(prop, "Id").stringValue = entry.Id;
            RequireRelativeProperty(prop, "Button").objectReferenceValue = entry.Button;
            RequireRelativeProperty(prop, "Root").objectReferenceValue = entry.Root;
            RequireRelativeProperty(prop, "IconRect").objectReferenceValue = entry.IconRect;
            RequireRelativeProperty(prop, "ActiveIndicator").objectReferenceValue = entry.ActiveIndicator;
            RequireRelativeProperty(prop, "PanelRoot").objectReferenceValue = entry.PanelRoot;
            RequireRelativeProperty(prop, "VisibleByDefault").boolValue = entry.VisibleByDefault;
        }

        private static CurrencyFlyAnimation CreateCurrencyFlyFx(
            string name,
            Transform parent,
            Sprite sprite,
            Color tint,
            RectTransform defaultTarget)
        {
            RectTransform fxRect = CreateAnchored(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            CurrencyFlyAnimation fx = fxRect.gameObject.AddComponent<CurrencyFlyAnimation>();
            SerializedObject so = new SerializedObject(fx);
            SetObjectRef(so, "_defaultTarget", defaultTarget);
            SetObjectRef(so, "_coinSprite", sprite);
            SetColor(so, "_coinTint", tint);
            RequireProperty(so, "_finishWhenDisabled").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
            return fx;
        }

        private static DailyWeeklyLoginPopupView BuildLoginPopup(
            Transform rootCanvas,
            BuildAssets assets,
            CurrencyFlyAnimation coinFlyFx,
            CurrencyFlyAnimation gemFlyFx,
            RectTransform coinFlyTarget,
            RectTransform gemFlyTarget)
        {
            PopupShellRefs shell = CreatePopupShell("LoginPopupCanvas", rootCanvas, assets, new Vector2(920f, 1240f), sortingOrder: 20);
            DailyWeeklyLoginPopupView view = shell.OverlayRoot.AddComponent<DailyWeeklyLoginPopupView>();

            RectTransform body = CreateInsetStretch("CardBody", shell.CardRect, 36f, 36f, 36f, 52f);
            VerticalLayoutGroup bodyLayout = body.gameObject.AddComponent<VerticalLayoutGroup>();
            bodyLayout.spacing = 24f;
            bodyLayout.childAlignment = TextAnchor.UpperCenter;
            bodyLayout.childControlWidth = true;
            bodyLayout.childControlHeight = false;
            bodyLayout.childForceExpandWidth = true;
            bodyLayout.childForceExpandHeight = false;

            RectTransform dailySection = CreateLayoutBox("DailySection", body, 250f);
            AddImage(dailySection, assets.RoundedRect, WarmSurface, Image.Type.Sliced, raycastTarget: false);

            RectTransform dailyTitle = CreateAnchored("DailyTitleImage", dailySection, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(300f, 44f), new Vector2(0f, -18f));
            AddImage(dailyTitle, assets.RoundedPill, DeepNavy, Image.Type.Sliced, raycastTarget: false);

            RectTransform dailyCard = CreateRect("DailyRewardCard", dailySection);
            dailyCard.anchorMin = new Vector2(0f, 0f);
            dailyCard.anchorMax = new Vector2(1f, 1f);
            dailyCard.offsetMin = new Vector2(24f, 22f);
            dailyCard.offsetMax = new Vector2(-24f, -76f);
            AddImage(dailyCard, assets.RoundedRect, Color.white, Image.Type.Sliced, raycastTarget: false);

            RectTransform dailyIconRect = CreateAnchored("DailyRewardIcon", dailyCard, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(96f, 96f), new Vector2(28f, 0f));
            Image dailyRewardIcon = AddImage(dailyIconRect, assets.Circle, SunnyGold, Image.Type.Simple, raycastTarget: false);

            RectTransform dailyAmountRect = CreateAnchored("DailyAmountText", dailyCard, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(220f, 64f), new Vector2(148f, 0f));
            TMP_Text dailyAmountText = CreateDynamicText(dailyAmountRect, assets.Font, "100", 48f, DeepNavy, TextAlignmentOptions.MidlineLeft);

            RectTransform dailyClaimRect = CreateAnchored("DailyClaimButton", dailyCard, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(240f, 92f), new Vector2(-24f, 0f));
            Button dailyClaimButton = CreateButtonWithVisual(dailyClaimRect, assets.RoundedPill, EmeraldGreen, Image.Type.Sliced);
            RectTransform dailyClaimLabel = CreateAnchored("DailyClaimLabelImage", dailyClaimRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(148f, 36f), Vector2.zero);
            AddImage(dailyClaimLabel, assets.RoundedPill, LabelPlaceholderLight, Image.Type.Sliced, raycastTarget: false);

            RectTransform dailyClaimedRect = CreateAnchored("DailyClaimedMark", dailyCard, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(52f, 52f), new Vector2(-18f, -18f));
            AddImage(dailyClaimedRect, assets.Circle, EmeraldGreen, Image.Type.Simple, raycastTarget: false);
            dailyClaimedRect.gameObject.SetActive(false);

            RectTransform weeklySection = CreateLayoutBox("WeeklySection", body, 860f);
            AddImage(weeklySection, assets.RoundedRect, WarmSurface, Image.Type.Sliced, raycastTarget: false);

            RectTransform weeklyTitle = CreateAnchored("WeeklyTitleImage", weeklySection, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(340f, 44f), new Vector2(0f, -18f));
            AddImage(weeklyTitle, assets.RoundedPill, DeepNavy, Image.Type.Sliced, raycastTarget: false);

            RectTransform weeklyGrid = CreateRect("WeeklyGrid", weeklySection);
            weeklyGrid.anchorMin = new Vector2(0f, 0f);
            weeklyGrid.anchorMax = new Vector2(1f, 1f);
            weeklyGrid.offsetMin = new Vector2(24f, 168f);
            weeklyGrid.offsetMax = new Vector2(-24f, -80f);

            RectTransform leftGrid = CreateRect("Days1To6Grid", weeklyGrid);
            leftGrid.anchorMin = new Vector2(0f, 0f);
            leftGrid.anchorMax = new Vector2(0.73f, 1f);
            leftGrid.offsetMin = Vector2.zero;
            leftGrid.offsetMax = new Vector2(-12f, 0f);
            GridLayoutGroup grid = leftGrid.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(180f, 290f);
            grid.spacing = new Vector2(12f, 16f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 3;
            grid.childAlignment = TextAnchor.MiddleCenter;

            WeeklyDaySlotView[] slots = new WeeklyDaySlotView[7];
            for (int i = 0; i < 6; i++)
            {
                slots[i] = CreateWeeklyDayCard($"Day_{i + 1}", leftGrid, assets, isFeatured: false, ((i + 1) * 100).ToString());
            }

            RectTransform day7Container = CreateRect("Day7Slot", weeklyGrid);
            day7Container.anchorMin = new Vector2(0.73f, 0f);
            day7Container.anchorMax = new Vector2(1f, 1f);
            day7Container.offsetMin = new Vector2(12f, 0f);
            day7Container.offsetMax = Vector2.zero;
            slots[6] = CreateWeeklyDayCard("Day_7", day7Container, assets, isFeatured: true, "1000");
            slots[6].Root.anchorMin = Vector2.zero;
            slots[6].Root.anchorMax = Vector2.one;
            slots[6].Root.offsetMin = Vector2.zero;
            slots[6].Root.offsetMax = Vector2.zero;

            RectTransform weeklyActions = CreateAnchored("WeeklyActions", weeklySection, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(-48f, 112f), new Vector2(0f, 28f));
            HorizontalLayoutGroup actionsLayout = weeklyActions.gameObject.AddComponent<HorizontalLayoutGroup>();
            actionsLayout.spacing = 24f;
            actionsLayout.childAlignment = TextAnchor.MiddleCenter;
            actionsLayout.childControlWidth = true;
            actionsLayout.childControlHeight = true;
            actionsLayout.childForceExpandWidth = true;
            actionsLayout.childForceExpandHeight = true;

            Button weeklyClaimButton = CreateLabeledImageButton("WeeklyClaimButton", "WeeklyClaimLabelImage", weeklyActions, assets, EmeraldGreen);
            Button streakRecoveryButton = CreateLabeledImageButton("StreakRecoveryButton", "StreakRecoveryLabelImage", weeklyActions, assets, RoyalBlue);
            streakRecoveryButton.gameObject.SetActive(false);

            Button closeButton = CreateTopRightCloseButton(shell.CardRect, assets);

            SerializedObject so = new SerializedObject(view);
            SetString(so, "_popupId", HomePopupIds.LoginRewards);
            SetObjectRef(so, "_popupRoot", shell.OverlayRoot);
            SetObjectRef(so, "_backdropCanvasGroup", shell.BackdropCanvasGroup);
            SetObjectRef(so, "_cardRect", shell.CardRect);
            SetObjectRef(so, "_closeButton", closeButton);
            SetObjectRef(so, "_backdropCloseButton", shell.BackdropCloseButton);
            SetObjectRef(so, "_gameFeelPreset", assets.Preset);

            SetObjectRef(so, "_dailySectionRoot", dailySection.gameObject);
            SetObjectRef(so, "_dailyRewardIcon", dailyRewardIcon);
            SetObjectRef(so, "_dailyAmountText", dailyAmountText);
            SetObjectRef(so, "_dailyClaimButton", dailyClaimButton);
            SetObjectRef(so, "_dailyClaimedMark", dailyClaimedRect.gameObject);

            SetObjectRef(so, "_weeklySectionRoot", weeklySection.gameObject);
            SerializedProperty slotsProp = RequireProperty(so, "_weeklyDaySlots");
            slotsProp.arraySize = slots.Length;
            for (int i = 0; i < slots.Length; i++)
            {
                SerializedProperty elem = slotsProp.GetArrayElementAtIndex(i);
                RequireRelativeProperty(elem, "Root").objectReferenceValue = slots[i].Root;
                RequireRelativeProperty(elem, "RewardIconImage").objectReferenceValue = slots[i].RewardIconImage;
                RequireRelativeProperty(elem, "AmountText").objectReferenceValue = slots[i].AmountText;
                RequireRelativeProperty(elem, "ClaimedMark").objectReferenceValue = slots[i].ClaimedMark;
                RequireRelativeProperty(elem, "CurrentHighlight").objectReferenceValue = slots[i].CurrentHighlight;
            }

            SetObjectRef(so, "_weeklyClaimButton", weeklyClaimButton);
            SetObjectRef(so, "_streakRecoveryButton", streakRecoveryButton);
            SetObjectRef(so, "_coinSprite", assets.Circle);
            SetObjectRef(so, "_gemSprite", assets.Circle);
            SetString(so, "_coinCurrencyId", "coin");
            SetString(so, "_gemCurrencyId", "gem");
            SetObjectRef(so, "_coinFlyFx", coinFlyFx);
            SetObjectRef(so, "_gemFlyFx", gemFlyFx);
            SetObjectRef(so, "_coinFlyTarget", coinFlyTarget);
            SetObjectRef(so, "_gemFlyTarget", gemFlyTarget);
            so.ApplyModifiedPropertiesWithoutUndo();

            shell.OverlayRoot.SetActive(false);
            return view;
        }

        private static WeeklyDaySlotView CreateWeeklyDayCard(
            string name,
            Transform parent,
            BuildAssets assets,
            bool isFeatured,
            string initialAmount)
        {
            RectTransform card = CreateRect(name, parent);

            RectTransform highlight = CreateInsetStretch("CurrentHighlight", card, -6f, -6f, -6f, -6f);
            AddImage(highlight, assets.RoundedRect, EmeraldGreen, Image.Type.Sliced, raycastTarget: false);
            highlight.gameObject.SetActive(false);

            RectTransform cardBg = CreateFullStretch("CardBackground", card);
            AddImage(cardBg, assets.RoundedRect, isFeatured ? SunnyGold : Color.white, Image.Type.Sliced, raycastTarget: false);

            RectTransform dayTitle = CreateAnchored("DayTitleImage", card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(isFeatured ? 148f : 116f, 34f), new Vector2(0f, -18f));
            AddImage(dayTitle, assets.RoundedPill, isFeatured ? DeepNavy : LabelPlaceholderDark, Image.Type.Sliced, raycastTarget: false);

            float iconSize = isFeatured ? 128f : 84f;
            RectTransform iconRect = CreateAnchored("RewardIcon", card, new Vector2(0.5f, 0.54f), new Vector2(0.5f, 0.54f), new Vector2(0.5f, 0.5f), new Vector2(iconSize, iconSize), Vector2.zero);
            Image rewardIcon = AddImage(iconRect, assets.Circle, isFeatured ? AmethystGem : SunnyGold, Image.Type.Simple, raycastTarget: false);

            RectTransform amountRect = CreateAnchored("AmountText", card, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(isFeatured ? 180f : 150f, 52f), new Vector2(0f, 22f));
            TMP_Text amountText = CreateDynamicText(amountRect, assets.Font, initialAmount, isFeatured ? 44f : 34f, DeepNavy, TextAlignmentOptions.Center);

            RectTransform claimed = CreateAnchored("ClaimedMark", card, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(44f, 44f), new Vector2(-12f, -12f));
            AddImage(claimed, assets.Circle, EmeraldGreen, Image.Type.Simple, raycastTarget: false);
            claimed.gameObject.SetActive(false);

            return new WeeklyDaySlotView
            {
                Root = card,
                RewardIconImage = rewardIcon,
                AmountText = amountText,
                ClaimedMark = claimed.gameObject,
                CurrentHighlight = highlight.gameObject
            };
        }

        private static void PopulateGameplayHud(GameObject root, RectTransform contentRoot, BuildAssets assets)
        {
            GameplayHudView hudView = root.AddComponent<GameplayHudView>();

            RectTransform topHud = CreateAnchored("TopHudCanvas", contentRoot, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 168f), Vector2.zero);
            topHud.gameObject.AddComponent<Canvas>();
            topHud.gameObject.AddComponent<GraphicRaycaster>();

            RectTransform pauseRect = CreateAnchored("PauseButton", topHud, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(116f, 116f), new Vector2(28f, 0f));
            Button pauseButton = CreateButtonWithVisual(pauseRect, assets.Circle, DarkPill, Image.Type.Simple);
            CreatePauseBars("PauseIcon", pauseRect, assets.RoundedPill);

            RectTransform centerCluster = CreateAnchored("TopCenterPills", topHud, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(560f, 116f), Vector2.zero);
            HorizontalLayoutGroup centerRow = centerCluster.gameObject.AddComponent<HorizontalLayoutGroup>();
            centerRow.spacing = 16f;
            centerRow.childAlignment = TextAnchor.MiddleCenter;
            centerRow.childControlWidth = false;
            centerRow.childControlHeight = false;

            RectTransform levelPill = CreateRect("LevelPill", centerCluster);
            levelPill.sizeDelta = new Vector2(320f, 92f);
            AddImage(levelPill, assets.RoundedPill, DarkPill, Image.Type.Sliced, raycastTarget: false);
            TMP_Text levelText = CreateDynamicText(CreateFullStretch("LevelText", levelPill), assets.Font, "Level 1", 40f, Color.white, TextAlignmentOptions.Center);

            RectTransform movesPill = CreateRect("MovesPill", centerCluster);
            movesPill.sizeDelta = new Vector2(160f, 92f);
            AddImage(movesPill, assets.RoundedPill, RoyalBlue, Image.Type.Sliced, raycastTarget: false);
            TMP_Text movesText = CreateDynamicText(CreateFullStretch("MovesText", movesPill), assets.Font, "20", 40f, Color.white, TextAlignmentOptions.Center);
            movesPill.gameObject.SetActive(false);

            RectTransform speedRect = CreateAnchored("SpeedToggleButton", topHud, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(132f, 92f), new Vector2(-28f, 0f));
            Button speedButton = CreateButtonWithVisual(speedRect, assets.RoundedPill, DarkPill, Image.Type.Sliced);
            Image speedImage = speedRect.GetComponent<Image>();
            RectTransform speedLabel = CreateAnchored("Speed2xLabelImage", speedRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(68f, 40f), Vector2.zero);
            AddImage(speedLabel, assets.RoundedPill, LabelPlaceholderLight, Image.Type.Sliced, raycastTarget: false);

            RectTransform boosterTray = CreateAnchored("BoosterTray", contentRoot, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(760f, 204f), new Vector2(0f, 36f));
            boosterTray.gameObject.AddComponent<Canvas>();
            boosterTray.gameObject.AddComponent<GraphicRaycaster>();
            HorizontalLayoutGroup trayRow = boosterTray.gameObject.AddComponent<HorizontalLayoutGroup>();
            trayRow.spacing = 48f;
            trayRow.childAlignment = TextAnchor.MiddleCenter;
            trayRow.childControlWidth = false;
            trayRow.childControlHeight = false;

            BoosterOptionSlotView[] boosterSlots = new BoosterOptionSlotView[3];
            for (int i = 0; i < 3; i++)
            {
                boosterSlots[i] = CreateBoosterSlot($"Booster_{i}", $"booster_{i + 1}", boosterTray, assets);
            }

            SerializedObject hudSo = new SerializedObject(hudView);
            SetObjectRef(hudSo, "_pauseButton", pauseButton);
            SetObjectRef(hudSo, "_levelText", levelText);
            SetString(hudSo, "_levelTextFormat", "Level {0}");
            SetObjectRef(hudSo, "_movesPillRoot", movesPill.gameObject);
            SetObjectRef(hudSo, "_movesText", movesText);
            SetObjectRef(hudSo, "_speedToggleButton", speedButton);
            SetObjectRef(hudSo, "_speedToggleImage", speedImage);
            SetObjectRef(hudSo, "_speedNormalSprite", assets.RoundedPill);
            SetObjectRef(hudSo, "_speedFastSprite", assets.RoundedPill);
            SetColor(hudSo, "_speedNormalColor", DarkPill);
            SetColor(hudSo, "_speedFastColor", SunnyGold);
            SerializedProperty slotsProp = RequireProperty(hudSo, "_boosterSlots");
            slotsProp.arraySize = boosterSlots.Length;
            for (int i = 0; i < boosterSlots.Length; i++)
            {
                slotsProp.GetArrayElementAtIndex(i).objectReferenceValue = boosterSlots[i];
            }

            hudSo.ApplyModifiedPropertiesWithoutUndo();

            BuildDifficultyIntroOverlay(root.transform, assets);
            BuildPausePopupOverlay(root.transform, assets);
            BuildWinPopupOverlay(root.transform, assets);
            BuildLosePopupOverlay(root.transform, assets);
        }

        private static BoosterOptionSlotView CreateBoosterSlot(
            string objectName,
            string boosterId,
            Transform parent,
            BuildAssets assets)
        {
            RectTransform slotRect = CreateRect(objectName, parent);
            slotRect.sizeDelta = new Vector2(180f, 180f);
            Button button = CreateButtonWithVisual(slotRect, assets.RoundedRect, CreamCard, Image.Type.Sliced);
            BoosterOptionSlotView slot = slotRect.gameObject.AddComponent<BoosterOptionSlotView>();

            RectTransform iconRect = CreateAnchored("IconImage", slotRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(96f, 96f), Vector2.zero);
            AddImage(iconRect, assets.Circle, RoyalBlue, Image.Type.Simple, raycastTarget: false);

            RectTransform countBadge = CreateAnchored("CountBadge", slotRect, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), new Vector2(64f, 64f), new Vector2(-12f, 12f));
            AddImage(countBadge, assets.Circle, DeepNavy, Image.Type.Simple, raycastTarget: false);
            TMP_Text countText = CreateDynamicText(CreateFullStretch("CountText", countBadge), assets.Font, "3", 32f, Color.white, TextAlignmentOptions.Center);

            RectTransform addBadge = CreateAnchored("AddBadge", slotRect, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), new Vector2(64f, 64f), new Vector2(-12f, 12f));
            AddImage(addBadge, assets.Circle, EmeraldGreen, Image.Type.Simple, raycastTarget: false);
            CreatePlusIcon("AddPlusImage", addBadge, assets.RoundedPill, Color.white, 28f, 6f);
            addBadge.gameObject.SetActive(false);

            RectTransform lockedOverlay = CreateFullStretch("LockedOverlay", slotRect);
            AddImage(lockedOverlay, assets.RoundedRect, new Color(0.08f, 0.12f, 0.20f, 0.65f), Image.Type.Sliced, raycastTarget: false);
            RectTransform lockIcon = CreateAnchored("LockIconImage", lockedOverlay, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(60f, 60f), Vector2.zero);
            AddImage(lockIcon, assets.Circle, MutedSlate, Image.Type.Simple, raycastTarget: false);
            lockedOverlay.gameObject.SetActive(false);

            SerializedObject so = new SerializedObject(slot);
            SetString(so, "_boosterId", boosterId);
            SetObjectRef(so, "_button", button);
            SetObjectRef(so, "_countBadgeRoot", countBadge.gameObject);
            SetObjectRef(so, "_countText", countText);
            SetObjectRef(so, "_addBadgeRoot", addBadge.gameObject);
            SetObjectRef(so, "_lockedOverlay", lockedOverlay.gameObject);
            so.ApplyModifiedPropertiesWithoutUndo();

            return slot;
        }

        private static void BuildDifficultyIntroOverlay(Transform rootCanvas, BuildAssets assets)
        {
            RectTransform overlay = CreateFullStretch("DifficultyIntroOverlay", rootCanvas);
            Canvas subCanvas = overlay.gameObject.AddComponent<Canvas>();
            subCanvas.overrideSorting = true;
            subCanvas.sortingOrder = 10;
            overlay.gameObject.AddComponent<GraphicRaycaster>();
            LevelDifficultyIntroView view = overlay.gameObject.AddComponent<LevelDifficultyIntroView>();

            RectTransform backdrop = CreateFullStretch("Backdrop", overlay);
            CanvasGroup backdropGroup = backdrop.gameObject.AddComponent<CanvasGroup>();
            Button skipButton = CreateButtonWithVisual(backdrop, null, DimBackdrop, Image.Type.Simple);

            LevelDifficultyIntroView.TierVisual easy = CreateEasyTierRoot(overlay, assets);
            LevelDifficultyIntroView.TierVisual hard = CreateRibbonTierRoot("HardTierRoot", overlay, assets, HardPurple);
            LevelDifficultyIntroView.TierVisual superHard = CreateRibbonTierRoot("SuperHardTierRoot", overlay, assets, SuperHardOrange);

            SerializedObject so = new SerializedObject(view);
            SetObjectRef(so, "_overlayRoot", overlay.gameObject);
            SetObjectRef(so, "_backdropCanvasGroup", backdropGroup);
            SetObjectRef(so, "_skipButton", skipButton);
            BindTierVisual(so, "_easyVisual", easy);
            BindTierVisual(so, "_hardVisual", hard);
            BindTierVisual(so, "_superHardVisual", superHard);
            so.ApplyModifiedPropertiesWithoutUndo();

            overlay.gameObject.SetActive(false);
        }

        private static LevelDifficultyIntroView.TierVisual CreateEasyTierRoot(Transform parent, BuildAssets assets)
        {
            RectTransform tierRoot = CreateFullStretch("EasyTierRoot", parent);
            RectTransform characterRect = CreateAnchored("CharacterRect", tierRoot, new Vector2(0.5f, 0.56f), new Vector2(0.5f, 0.56f), new Vector2(0.5f, 0.5f), new Vector2(320f, 320f), Vector2.zero);
            AddImage(characterRect, assets.Circle, SunnyGold, Image.Type.Simple, raycastTarget: false);

            RectTransform titleRect = CreateAnchored("TitleRect", tierRoot, new Vector2(0.5f, 0.42f), new Vector2(0.5f, 0.42f), new Vector2(0.5f, 0.5f), new Vector2(560f, 120f), Vector2.zero);
            AddImage(titleRect, assets.RoundedPill, EmeraldGreen, Image.Type.Sliced, raycastTarget: false);

            tierRoot.gameObject.SetActive(false);
            return new LevelDifficultyIntroView.TierVisual
            {
                Root = tierRoot.gameObject,
                RibbonRect = null,
                CharacterRect = characterRect,
                TitleRect = titleRect
            };
        }

        private static LevelDifficultyIntroView.TierVisual CreateRibbonTierRoot(
            string name,
            Transform parent,
            BuildAssets assets,
            Color ribbonColor)
        {
            RectTransform tierRoot = CreateFullStretch(name, parent);

            RectTransform ribbonRect = CreateAnchored("RibbonRect", tierRoot, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 260f), Vector2.zero);
            AddImage(ribbonRect, assets.RoundedRect, ribbonColor, Image.Type.Sliced, raycastTarget: false);

            RectTransform characterRect = CreateAnchored("CharacterRect", tierRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(240f, 240f), new Vector2(-280f, 16f));
            AddImage(characterRect, assets.Circle, SunnyGold, Image.Type.Simple, raycastTarget: false);

            RectTransform titleRect = CreateAnchored("TitleRect", tierRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(480f, 128f), new Vector2(130f, 0f));
            AddImage(titleRect, assets.RoundedPill, LabelPlaceholderLight, Image.Type.Sliced, raycastTarget: false);

            tierRoot.gameObject.SetActive(false);
            return new LevelDifficultyIntroView.TierVisual
            {
                Root = tierRoot.gameObject,
                RibbonRect = ribbonRect,
                CharacterRect = characterRect,
                TitleRect = titleRect
            };
        }

        private static void BindTierVisual(SerializedObject so, string fieldName, LevelDifficultyIntroView.TierVisual visual)
        {
            SerializedProperty prop = RequireProperty(so, fieldName);
            RequireRelativeProperty(prop, "Root").objectReferenceValue = visual.Root;
            RequireRelativeProperty(prop, "RibbonRect").objectReferenceValue = visual.RibbonRect;
            RequireRelativeProperty(prop, "CharacterRect").objectReferenceValue = visual.CharacterRect;
            RequireRelativeProperty(prop, "TitleRect").objectReferenceValue = visual.TitleRect;
        }

        private static void BuildPausePopupOverlay(Transform rootCanvas, BuildAssets assets)
        {
            PopupShellRefs shell = CreatePopupShell("PausePopupOverlay", rootCanvas, assets, new Vector2(900f, 920f), sortingOrder: 20);
            GameplayPausePopupView view = shell.OverlayRoot.AddComponent<GameplayPausePopupView>();

            RectTransform body = CreateInsetStretch("CardBody", shell.CardRect, 44f, 44f, 44f, 56f);
            VerticalLayoutGroup layout = body.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 28f;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            CreateStaticLabelHeader("PauseTitleImage", body, assets.RoundedPill, DeepNavy, 360f, 64f);
            AudioHapticsRefs audioRefs = BuildAudioHapticsControls(body, assets);

            RectTransform actionRow = CreateLayoutBox("BottomActions", body, 128f);
            HorizontalLayoutGroup actions = actionRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            actions.spacing = 28f;
            actions.childAlignment = TextAnchor.MiddleCenter;
            actions.childControlWidth = true;
            actions.childControlHeight = true;
            actions.childForceExpandWidth = true;
            actions.childForceExpandHeight = true;

            Button restartButton = CreateLabeledImageButton("RestartButton", "RestartLabelImage", actionRow, assets, SunnyGold);
            Button homeButton = CreateLabeledImageButton("HomeButton", "HomeLabelImage", actionRow, assets, CoralRed);

            Button closeButton = CreateTopRightCloseButton(shell.CardRect, assets);

            SerializedObject so = new SerializedObject(view);
            SetObjectRef(so, "_popupRoot", shell.OverlayRoot);
            SetObjectRef(so, "_backdropCanvasGroup", shell.BackdropCanvasGroup);
            SetObjectRef(so, "_cardRect", shell.CardRect);
            SetObjectRef(so, "_closeButton", closeButton);
            SetObjectRef(so, "_backdropCloseButton", shell.BackdropCloseButton);
            BindAudioHaptics(so, audioRefs, assets);
            SetObjectRef(so, "_restartButton", restartButton);
            SetObjectRef(so, "_homeButton", homeButton);
            SetObjectRef(so, "_gameFeelPreset", assets.Preset);
            so.ApplyModifiedPropertiesWithoutUndo();

            shell.OverlayRoot.SetActive(false);
        }

        private static void BuildWinPopupOverlay(Transform rootCanvas, BuildAssets assets)
        {
            PopupShellRefs shell = CreatePopupShell("WinPopupOverlay", rootCanvas, assets, new Vector2(920f, 1120f), sortingOrder: 30, interactiveBackdrop: false);
            WinPopupView view = shell.OverlayRoot.AddComponent<WinPopupView>();

            RectTransform titleRect = CreateAnchored("WinTitleImage", shell.CardRect, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(560f, 120f), new Vector2(0f, -12f));
            AddImage(titleRect, assets.RoundedPill, SunnyGold, Image.Type.Sliced, raycastTarget: false);

            RectTransform stageRect = CreateAnchored("CelebrationStage", shell.CardRect, new Vector2(0.5f, 0.62f), new Vector2(0.5f, 0.62f), new Vector2(0.5f, 0.5f), new Vector2(620f, 420f), Vector2.zero);
            AddImage(stageRect, assets.RoundedRect, WarmSurface, Image.Type.Sliced, raycastTarget: false);

            RectTransform vfxAnchor = CreateAnchored("VfxAnchor", stageRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            RectTransform rewardGroupRect = CreateAnchored("RewardGroup", shell.CardRect, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(820f, 340f), new Vector2(0f, 48f));
            CanvasGroup rewardGroup = rewardGroupRect.gameObject.AddComponent<CanvasGroup>();
            VerticalLayoutGroup rewardLayout = rewardGroupRect.gameObject.AddComponent<VerticalLayoutGroup>();
            rewardLayout.spacing = 24f;
            rewardLayout.childAlignment = TextAnchor.MiddleCenter;
            rewardLayout.childControlWidth = true;
            rewardLayout.childControlHeight = false;
            rewardLayout.childForceExpandWidth = true;
            rewardLayout.childForceExpandHeight = false;

            RectTransform adBtnRect = CreateLayoutBox("AdRewardButton", rewardGroupRect, 140f);
            Button adRewardButton = CreateButtonWithVisual(adBtnRect, assets.RoundedPill, EmeraldGreen, Image.Type.Sliced);
            RectTransform adBadge = CreateAnchored("AdBadgeImage", adBtnRect, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(92f, 64f), new Vector2(36f, 0f));
            AddImage(adBadge, assets.RoundedRect, RoyalBlue, Image.Type.Sliced, raycastTarget: false);
            RectTransform adAmountRect = CreateAnchored("AdRewardAmountText", adBtnRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(280f, 80f), Vector2.zero);
            TMP_Text adRewardAmountText = CreateDynamicText(adAmountRect, assets.Font, "100", 52f, Color.white, TextAlignmentOptions.Center);
            RectTransform adCoinIcon = CreateAnchored("AdCoinImage", adBtnRect, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(68f, 68f), new Vector2(-42f, 0f));
            AddImage(adCoinIcon, assets.Circle, SunnyGold, Image.Type.Simple, raycastTarget: false);

            RectTransform claimBtnRect = CreateLayoutBox("ClaimRewardButton", rewardGroupRect, 124f);
            Button claimRewardButton = CreateButtonWithVisual(claimBtnRect, assets.RoundedPill, RoyalBlue, Image.Type.Sliced);
            RectTransform baseAmountRect = CreateAnchored("BaseRewardAmountText", claimBtnRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(260f, 72f), new Vector2(-36f, 0f));
            TMP_Text baseRewardAmountText = CreateDynamicText(baseAmountRect, assets.Font, "50", 46f, Color.white, TextAlignmentOptions.Center);
            RectTransform baseCoinIcon = CreateAnchored("BaseCoinImage", claimBtnRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(60f, 60f), new Vector2(110f, 0f));
            AddImage(baseCoinIcon, assets.Circle, SunnyGold, Image.Type.Simple, raycastTarget: false);

            RectTransform navGroupRect = CreateAnchored("NavigationGroup", shell.CardRect, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(820f, 160f), new Vector2(0f, 96f));
            CanvasGroup navGroup = navGroupRect.gameObject.AddComponent<CanvasGroup>();
            navGroup.alpha = 0f;
            navGroup.interactable = false;
            navGroup.blocksRaycasts = false;
            HorizontalLayoutGroup navLayout = navGroupRect.gameObject.AddComponent<HorizontalLayoutGroup>();
            navLayout.spacing = 28f;
            navLayout.childAlignment = TextAnchor.MiddleCenter;
            navLayout.childControlWidth = true;
            navLayout.childControlHeight = true;
            navLayout.childForceExpandWidth = true;
            navLayout.childForceExpandHeight = true;

            Button homeButton = CreateLabeledImageButton("HomeButton", "HomeLabelImage", navGroupRect, assets, RoyalBlue);
            Button nextLevelButton = CreateLabeledImageButton("NextLevelButton", "NextLevelLabelImage", navGroupRect, assets, EmeraldGreen);
            navGroupRect.gameObject.SetActive(false);

            SerializedObject so = new SerializedObject(view);
            SetObjectRef(so, "_popupRoot", shell.OverlayRoot);
            SetObjectRef(so, "_backdropCanvasGroup", shell.BackdropCanvasGroup);
            SetObjectRef(so, "_cardRect", shell.CardRect);
            SetObjectRef(so, "_vfxAnchor", vfxAnchor);
            SetObjectRef(so, "_rewardGroup", rewardGroup);
            SetObjectRef(so, "_adRewardButton", adRewardButton);
            SetObjectRef(so, "_adRewardAmountText", adRewardAmountText);
            SetObjectRef(so, "_claimRewardButton", claimRewardButton);
            SetObjectRef(so, "_baseRewardAmountText", baseRewardAmountText);
            SetObjectRef(so, "_navigationGroup", navGroup);
            SetObjectRef(so, "_nextLevelButton", nextLevelButton);
            SetObjectRef(so, "_homeButton", homeButton);
            SetObjectRef(so, "_gameFeelPreset", assets.Preset);
            so.ApplyModifiedPropertiesWithoutUndo();

            shell.OverlayRoot.SetActive(false);
        }

        private static void BuildLosePopupOverlay(Transform rootCanvas, BuildAssets assets)
        {
            PopupShellRefs shell = CreatePopupShell("LosePopupOverlay", rootCanvas, assets, new Vector2(920f, 1080f), sortingOrder: 30, interactiveBackdrop: false);
            LosePopupView view = shell.OverlayRoot.AddComponent<LosePopupView>();

            RectTransform reviveGroupRect = CreateInsetStretch("ReviveGroup", shell.CardRect, 40f, 44f, 40f, 48f);
            CanvasGroup reviveGroup = reviveGroupRect.gameObject.AddComponent<CanvasGroup>();

            RectTransform reviveTitle = CreateAnchored("ReviveTitleImage", reviveGroupRect, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(520f, 84f), new Vector2(0f, -12f));
            AddImage(reviveTitle, assets.RoundedPill, CoralRed, Image.Type.Sliced, raycastTarget: false);

            RectTransform reviveSubtitle = CreateAnchored("ReviveSubtitleImage", reviveGroupRect, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(440f, 48f), new Vector2(0f, -116f));
            AddImage(reviveSubtitle, assets.RoundedPill, LabelPlaceholderDark, Image.Type.Sliced, raycastTarget: false);

            RectTransform offersRow = CreateAnchored("OffersRow", reviveGroupRect, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 460f), new Vector2(0f, 10f));
            HorizontalLayoutGroup offersLayout = offersRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            offersLayout.spacing = 28f;
            offersLayout.childAlignment = TextAnchor.MiddleCenter;
            offersLayout.childControlWidth = true;
            offersLayout.childControlHeight = true;
            offersLayout.childForceExpandWidth = true;
            offersLayout.childForceExpandHeight = true;

            RectTransform paidColumn = CreateRect("PaidOfferColumn", offersRow);
            AddImage(paidColumn, assets.RoundedRect, WarmSurface, Image.Type.Sliced, raycastTarget: false);
            RectTransform paidOfferImg = CreateAnchored("PaidOfferImage", paidColumn, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(220f, 220f), new Vector2(0f, -32f));
            AddImage(paidOfferImg, assets.Circle, SunnyGold, Image.Type.Simple, raycastTarget: false);
            RectTransform payBtnRect = CreateAnchored("PayContinueButton", paidColumn, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(320f, 112f), new Vector2(0f, 28f));
            Button payContinueButton = CreateButtonWithVisual(payBtnRect, assets.RoundedPill, EmeraldGreen, Image.Type.Sliced);
            RectTransform payCoinIcon = CreateAnchored("PayCoinImage", payBtnRect, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(56f, 56f), new Vector2(28f, 0f));
            AddImage(payCoinIcon, assets.Circle, SunnyGold, Image.Type.Simple, raycastTarget: false);
            RectTransform payCostRect = CreateAnchored("PayCostText", payBtnRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(180f, 64f), new Vector2(32f, 0f));
            TMP_Text payCostText = CreateDynamicText(payCostRect, assets.Font, "100", 44f, Color.white, TextAlignmentOptions.Center);

            RectTransform adColumn = CreateRect("AdOfferColumn", offersRow);
            AddImage(adColumn, assets.RoundedRect, WarmSurface, Image.Type.Sliced, raycastTarget: false);
            RectTransform adOfferImg = CreateAnchored("AdOfferImage", adColumn, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(220f, 220f), new Vector2(0f, -32f));
            AddImage(adOfferImg, assets.Circle, RoyalBlue, Image.Type.Simple, raycastTarget: false);
            RectTransform adBtnRect = CreateAnchored("AdContinueButton", adColumn, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(320f, 112f), new Vector2(0f, 28f));
            Button adContinueButton = CreateButtonWithVisual(adBtnRect, assets.RoundedPill, RoyalBlue, Image.Type.Sliced);
            RectTransform adBadgeImg = CreateAnchored("AdBadgeImage", adBtnRect, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(64f, 48f), new Vector2(24f, 0f));
            AddImage(adBadgeImg, assets.RoundedRect, SunnyGold, Image.Type.Sliced, raycastTarget: false);
            RectTransform adLabelImg = CreateAnchored("AdContinueLabelImage", adBtnRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(160f, 40f), new Vector2(32f, 0f));
            AddImage(adLabelImg, assets.RoundedPill, LabelPlaceholderLight, Image.Type.Sliced, raycastTarget: false);

            RectTransform giveUpRect = CreateAnchored("GiveUpButton", reviveGroupRect, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(360f, 100f), new Vector2(0f, 16f));
            Button giveUpButton = CreateButtonWithVisual(giveUpRect, assets.RoundedPill, MutedSlate, Image.Type.Sliced);
            RectTransform giveUpLabel = CreateAnchored("GiveUpLabelImage", giveUpRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(200f, 38f), Vector2.zero);
            AddImage(giveUpLabel, assets.RoundedPill, LabelPlaceholderLight, Image.Type.Sliced, raycastTarget: false);

            RectTransform navGroupRect = CreateInsetStretch("NavigationGroup", shell.CardRect, 40f, 44f, 40f, 48f);
            CanvasGroup navGroup = navGroupRect.gameObject.AddComponent<CanvasGroup>();
            navGroup.alpha = 0f;
            navGroup.interactable = false;
            navGroup.blocksRaycasts = false;

            RectTransform loseTitle = CreateAnchored("LoseTitleImage", navGroupRect, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(520f, 108f), new Vector2(0f, -80f));
            AddImage(loseTitle, assets.RoundedPill, CoralRed, Image.Type.Sliced, raycastTarget: false);

            RectTransform navButtons = CreateAnchored("NavigationButtons", navGroupRect, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 156f), new Vector2(0f, 80f));
            HorizontalLayoutGroup navLayout = navButtons.gameObject.AddComponent<HorizontalLayoutGroup>();
            navLayout.spacing = 28f;
            navLayout.childAlignment = TextAnchor.MiddleCenter;
            navLayout.childControlWidth = true;
            navLayout.childControlHeight = true;
            navLayout.childForceExpandWidth = true;
            navLayout.childForceExpandHeight = true;

            Button homeButton = CreateLabeledImageButton("HomeButton", "HomeLabelImage", navButtons, assets, RoyalBlue);
            Button retryButton = CreateLabeledImageButton("RetryButton", "RetryLabelImage", navButtons, assets, EmeraldGreen);
            navGroupRect.gameObject.SetActive(false);

            SerializedObject so = new SerializedObject(view);
            SetObjectRef(so, "_popupRoot", shell.OverlayRoot);
            SetObjectRef(so, "_backdropCanvasGroup", shell.BackdropCanvasGroup);
            SetObjectRef(so, "_cardRect", shell.CardRect);
            SetObjectRef(so, "_reviveGroup", reviveGroup);
            SetObjectRef(so, "_payContinueButton", payContinueButton);
            SetObjectRef(so, "_payCostText", payCostText);
            SetObjectRef(so, "_adContinueButton", adContinueButton);
            SetObjectRef(so, "_giveUpButton", giveUpButton);
            SetObjectRef(so, "_navigationGroup", navGroup);
            SetObjectRef(so, "_retryButton", retryButton);
            SetObjectRef(so, "_homeButton", homeButton);
            SetObjectRef(so, "_gameFeelPreset", assets.Preset);
            so.ApplyModifiedPropertiesWithoutUndo();

            shell.OverlayRoot.SetActive(false);
        }

        private static GameObject CreateRootCanvas(string name, out RectTransform contentRoot)
        {
            var go = new GameObject(name, typeof(RectTransform));
            Canvas canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;

            CanvasScaler scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            go.AddComponent<GraphicRaycaster>();

            RectTransform safeAreaRoot = CreateFullStretch("SafeAreaRoot", go.transform);
            safeAreaRoot.gameObject.AddComponent<SafeAreaFitter>();

            contentRoot = CreateFullStretch("ContentRoot", safeAreaRoot);
            ResponsiveWidthFitter widthFitter = contentRoot.gameObject.AddComponent<ResponsiveWidthFitter>();
            widthFitter.MaxWidth = ContentMaxWidth;

            return go;
        }

        private static PopupShellRefs CreatePopupShell(
            string name,
            Transform rootCanvas,
            BuildAssets assets,
            Vector2 cardSize,
            int sortingOrder,
            bool interactiveBackdrop = true)
        {
            RectTransform overlay = CreateFullStretch(name, rootCanvas);
            Canvas subCanvas = overlay.gameObject.AddComponent<Canvas>();
            subCanvas.overrideSorting = true;
            subCanvas.sortingOrder = sortingOrder;
            overlay.gameObject.AddComponent<GraphicRaycaster>();

            RectTransform backdrop = CreateFullStretch("Backdrop", overlay);
            CanvasGroup backdropGroup = backdrop.gameObject.AddComponent<CanvasGroup>();
            Button backdropCloseButton = null;
            if (interactiveBackdrop)
            {
                backdropCloseButton = CreateButtonWithVisual(backdrop, null, DimBackdrop, Image.Type.Simple);
            }
            else
            {
                AddImage(backdrop, null, DimBackdrop, Image.Type.Simple, raycastTarget: true);
            }

            RectTransform safeArea = CreateFullStretch("SafeAreaRoot", overlay);
            safeArea.gameObject.AddComponent<SafeAreaFitter>();

            RectTransform contentRoot = CreateFullStretch("ContentRoot", safeArea);
            ResponsiveWidthFitter widthFitter = contentRoot.gameObject.AddComponent<ResponsiveWidthFitter>();
            widthFitter.MaxWidth = ContentMaxWidth;

            RectTransform cardRect = CreateAnchored("ModalCard", contentRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), cardSize, Vector2.zero);
            AddImage(cardRect, assets.RoundedRect, CreamCard, Image.Type.Sliced, raycastTarget: true);

            return new PopupShellRefs
            {
                OverlayRoot = overlay.gameObject,
                BackdropCanvasGroup = backdropGroup,
                BackdropCloseButton = backdropCloseButton,
                CardRect = cardRect
            };
        }

        private static Button CreateTopRightCloseButton(RectTransform cardRect, BuildAssets assets)
        {
            RectTransform closeRect = CreateAnchored("CloseButton", cardRect, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(84f, 84f), new Vector2(-12f, -12f));
            Button closeButton = CreateButtonWithVisual(closeRect, assets.Circle, CoralRed, Image.Type.Simple);
            CreateCloseCross("CloseIcon", closeRect, assets.RoundedPill);
            return closeButton;
        }

        private static Button CreateLabeledImageButton(
            string buttonName,
            string labelImageName,
            Transform parent,
            BuildAssets assets,
            Color backgroundColor)
        {
            RectTransform btnRect = CreateRect(buttonName, parent);
            Button button = CreateButtonWithVisual(btnRect, assets.RoundedPill, backgroundColor, Image.Type.Sliced);

            RectTransform labelRect = CreateAnchored(labelImageName, btnRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(190f, 40f), Vector2.zero);
            AddImage(labelRect, assets.RoundedPill, LabelPlaceholderLight, Image.Type.Sliced, raycastTarget: false);
            return button;
        }

        private static void CreateStaticLabelHeader(
            string name,
            Transform parent,
            Sprite sprite,
            Color color,
            float width,
            float height)
        {
            RectTransform headerBox = CreateLayoutBox(name + "Row", parent, height);
            RectTransform labelRect = CreateAnchored(name, headerBox, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(width, height), Vector2.zero);
            AddImage(labelRect, sprite, color, Image.Type.Sliced, raycastTarget: false);
        }

        private static RectTransform CreateLayoutBox(string name, Transform parent, float height)
        {
            RectTransform rect = CreateRect(name, parent);
            rect.sizeDelta = new Vector2(0f, height);
            LayoutElement le = rect.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;
            return rect;
        }

        private static void CreatePlusIcon(string name, Transform parent, Sprite sprite, Color color, float length, float thickness)
        {
            RectTransform holder = CreateAnchored(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(length, length), Vector2.zero);
            RectTransform hBar = CreateAnchored("HBar", holder, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(length, thickness), Vector2.zero);
            AddImage(hBar, sprite, color, Image.Type.Sliced, raycastTarget: false);
            RectTransform vBar = CreateAnchored("VBar", holder, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(thickness, length), Vector2.zero);
            AddImage(vBar, sprite, color, Image.Type.Sliced, raycastTarget: false);
        }

        private static void CreateCloseCross(string name, Transform parent, Sprite sprite)
        {
            RectTransform holder = CreateAnchored(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(40f, 40f), Vector2.zero);
            RectTransform barA = CreateAnchored("BarA", holder, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(42f, 8f), Vector2.zero);
            barA.localRotation = Quaternion.Euler(0f, 0f, 45f);
            AddImage(barA, sprite, Color.white, Image.Type.Sliced, raycastTarget: false);
            RectTransform barB = CreateAnchored("BarB", holder, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(42f, 8f), Vector2.zero);
            barB.localRotation = Quaternion.Euler(0f, 0f, -45f);
            AddImage(barB, sprite, Color.white, Image.Type.Sliced, raycastTarget: false);
        }

        private static void CreatePauseBars(string name, Transform parent, Sprite sprite)
        {
            RectTransform holder = CreateAnchored(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(44f, 48f), Vector2.zero);
            RectTransform leftBar = CreateAnchored("LeftBar", holder, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(14f, 46f), new Vector2(-12f, 0f));
            AddImage(leftBar, sprite, Color.white, Image.Type.Sliced, raycastTarget: false);
            RectTransform rightBar = CreateAnchored("RightBar", holder, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(14f, 46f), new Vector2(12f, 0f));
            AddImage(rightBar, sprite, Color.white, Image.Type.Sliced, raycastTarget: false);
        }

        private static Button CreateButtonWithVisual(RectTransform rect, Sprite sprite, Color color, Image.Type imageType)
        {
            Image image = AddImage(rect, sprite, color, imageType, raycastTarget: true);
            Button button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            return button;
        }

        private static Image AddImage(RectTransform rect, Sprite sprite, Color color, Image.Type imageType, bool raycastTarget)
        {
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.type = imageType;
            image.raycastTarget = raycastTarget;
            return image;
        }

        private static TMP_Text CreateDynamicText(
            RectTransform rect,
            TMP_FontAsset font,
            string text,
            float fontSize,
            Color color,
            TextAlignmentOptions alignment)
        {
            TextMeshProUGUI tmp = rect.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null)
            {
                tmp.font = font;
            }

            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            RectTransform rect = (RectTransform)go.transform;
            rect.SetParent(parent, worldPositionStays: false);
            return rect;
        }

        private static RectTransform CreateFullStretch(string name, Transform parent)
        {
            RectTransform rect = CreateRect(name, parent);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return rect;
        }

        private static RectTransform CreateInsetStretch(string name, Transform parent, float left, float bottom, float right, float top)
        {
            RectTransform rect = CreateRect(name, parent);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
            return rect;
        }

        private static RectTransform CreateAnchored(
            string name,
            Transform parent,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 pivot,
            Vector2 sizeDelta,
            Vector2 anchoredPosition)
        {
            RectTransform rect = CreateRect(name, parent);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.sizeDelta = sizeDelta;
            rect.anchoredPosition = anchoredPosition;
            return rect;
        }

        private static SerializedProperty RequireProperty(SerializedObject so, string propertyPath)
        {
            SerializedProperty prop = so.FindProperty(propertyPath);
            if (prop == null)
            {
                throw new InvalidOperationException($"Serialized property '{propertyPath}' not found on '{so.targetObject.GetType().FullName}'.");
            }

            return prop;
        }

        private static SerializedProperty RequireRelativeProperty(SerializedProperty parent, string relativePath)
        {
            SerializedProperty prop = parent.FindPropertyRelative(relativePath);
            if (prop == null)
            {
                throw new InvalidOperationException($"Relative property '{relativePath}' not found under '{parent.propertyPath}'.");
            }

            return prop;
        }

        private static void SetObjectRef(SerializedObject so, string propertyPath, UnityObject value)
        {
            RequireProperty(so, propertyPath).objectReferenceValue = value;
        }

        private static void SetString(SerializedObject so, string propertyPath, string value)
        {
            RequireProperty(so, propertyPath).stringValue = value;
        }

        private static void SetColor(SerializedObject so, string propertyPath, Color value)
        {
            RequireProperty(so, propertyPath).colorValue = value;
        }

        private static Sprite EnsureProceduralSprite(string assetPath, int size, float radius, float border)
        {
            EnsureDirectoryForAssetPath(assetPath);

            byte[] png;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false);
            try
            {
                Color[] pixels = new Color[size * size];
                float half = size * 0.5f;
                float innerHalf = half - radius;

                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float dx = Mathf.Abs((x + 0.5f) - half) - innerHalf;
                        float dy = Mathf.Abs((y + 0.5f) - half) - innerHalf;
                        float dist = Mathf.Sqrt(Mathf.Max(dx, 0f) * Mathf.Max(dx, 0f) + Mathf.Max(dy, 0f) * Mathf.Max(dy, 0f))
                            + Mathf.Min(Mathf.Max(dx, dy), 0f) - radius;
                        float alpha = Mathf.Clamp01(0.5f - dist);
                        pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                    }
                }

                tex.SetPixels(pixels);
                tex.Apply();
                png = tex.EncodeToPNG();
            }
            finally
            {
                UnityObject.DestroyImmediate(tex);
            }

            File.WriteAllBytes(ToFullPath(assetPath), png);

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(assetPath);
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spriteBorder = border > 0f ? new Vector4(border, border, border, border) : Vector4.zero;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.filterMode = FilterMode.Bilinear;
                importer.SaveAndReimport();
            }

            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            if (sprite == null)
            {
                throw new IOException($"Failed to load procedural sprite at '{assetPath}'.");
            }

            return sprite;
        }

        private static TMP_FontAsset ResolveDefaultFont()
        {
            if (TMP_Settings.defaultFontAsset != null)
            {
                return TMP_Settings.defaultFontAsset;
            }

            TMP_FontAsset liberation = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(
                "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
            if (liberation != null)
            {
                return liberation;
            }

            string[] guids = AssetDatabase.FindAssets("t:TMP_FontAsset");
            if (guids.Length > 0)
            {
                return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(guids[0]));
            }

            return null;
        }

        private static void EnsureDirectoryForAssetPath(string assetPath)
        {
            string fullPath = ToFullPath(assetPath);
            string directory = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }
        }

        private static string ToFullPath(string assetPath)
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            return Path.Combine(projectRoot, assetPath);
        }
    }
}
