using System.IO;
using PuzzleKit.Core;
using PuzzleKit.GameFeel;
using PuzzleKit.Starter;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

namespace PuzzleKit.Starter.Editor
{
    public static class UIGameFeelDemoSceneBuilder
    {
        private const string ScenePath = "Assets/Starter/Scenes/UIGameFeelDemo.unity";
        private const string SpriteFolder = "Assets/Starter/UI/Sprites";
        private const string RoundedCardSpritePath = SpriteFolder + "/RoundedCard.png";
        private const string RoundedPillSpritePath = SpriteFolder + "/RoundedPill.png";
        private const string ConfigFolder = "Assets/Starter/Configs/";
        private const string AudioMixerPath = "Assets/Starter/Audio/PuzzleKitAudioMixer.mixer";

        [MenuItem("Tools/PuzzleKit/Build UI Game Feel Demo Scene")]
        public static void BuildSceneMenu()
        {
            BuildScene();
        }

        public static string BuildScene()
        {
            Sprite cardSprite = EnsureRoundedSprite(RoundedCardSpritePath, 128, 28f, 30f);
            Sprite pillSprite = EnsureRoundedSprite(RoundedPillSpritePath, 128, 32f, 34f);
            TMP_FontAsset font = ResolveDefaultFont();

            EnsureDirectoryForAssetPath(ScenePath);
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            CreateMainCamera();
            CreateEventSystem();

            var controllerGo = new GameObject("UIGameFeelDemoController");
            UIGameFeelDemoController controller = controllerGo.AddComponent<UIGameFeelDemoController>();
            AudioSource musicSource = controllerGo.AddComponent<AudioSource>();
            musicSource.playOnAwake = false;
            musicSource.loop = true;
            AudioSource sfxSource = controllerGo.AddComponent<AudioSource>();
            sfxSource.playOnAwake = false;
            AssignAudioMixerGroups(musicSource, sfxSource);
#if PUZZLEKIT_DEBUG || DEBUG || UNITY_EDITOR
            DebugOverlay debugOverlay = controllerGo.AddComponent<DebugOverlay>();
#endif

            GameObject rootCanvasGo = CreateRootCanvas();
            CreateBackdrop(rootCanvasGo.transform, cardSprite);

            RectTransform safeAreaRoot = CreateFullStretch("SafeAreaRoot", rootCanvasGo.transform);
            safeAreaRoot.gameObject.AddComponent<SafeAreaFitter>();

            RectTransform contentRoot = CreateFullStretch("ContentRoot", safeAreaRoot);
            ResponsiveWidthFitter widthFitter = contentRoot.gameObject.AddComponent<ResponsiveWidthFitter>();
            widthFitter.MaxWidth = 1120f;

            var refs = new SceneUiRefs();
            BuildTopHud(contentRoot, pillSprite, font, refs);

            RectTransform tabContentRoot = CreateRect("TabContentRoot", contentRoot);
            tabContentRoot.anchorMin = Vector2.zero;
            tabContentRoot.anchorMax = Vector2.one;
            tabContentRoot.offsetMin = new Vector2(36f, 196f);
            tabContentRoot.offsetMax = new Vector2(-36f, -164f);

            BuildHomePanel(tabContentRoot, cardSprite, pillSprite, font, refs);
            BuildShopPanel(tabContentRoot, cardSprite, pillSprite, font, refs);
            BuildSettingsPanel(tabContentRoot, cardSprite, pillSprite, font, refs);
            BuildBottomTabBar(contentRoot, pillSprite, font, refs);
            BuildToastBanner(contentRoot, pillSprite, font, refs);
            BuildPopupOverlay(rootCanvasGo.transform, cardSprite, pillSprite, font, refs);

            SerializedObject so = new SerializedObject(controller);
            AssignConfigs(so, musicSource, sfxSource);
#if PUZZLEKIT_DEBUG || DEBUG || UNITY_EDITOR
            so.FindProperty("_debugOverlay").objectReferenceValue = debugOverlay;
#endif
            AssignUiRefs(so, refs, pillSprite);
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.Refresh();
            return ScenePath;
        }

        private static void CreateMainCamera()
        {
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = CasualPalette.BackdropDeepBlue;
            cam.orthographic = true;
            camGo.AddComponent<AudioListener>();
        }

        private static void CreateEventSystem()
        {
            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();
        }

        private static GameObject CreateRootCanvas()
        {
            var go = new GameObject("RootCanvas", typeof(RectTransform));
            Canvas canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            UnityEngine.UI.CanvasScaler scaler = go.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 2340f);
            scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.Expand;
            go.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            return go;
        }

        private static void CreateBackdrop(Transform parent, Sprite cardSprite)
        {
            RectTransform bg = CreateFullStretch("Backdrop", parent);
            UnityEngine.UI.Image bgImg = bg.gameObject.AddComponent<UnityEngine.UI.Image>();
            bgImg.color = CasualPalette.BackdropDeepBlue;
            bgImg.raycastTarget = false;

            RectTransform skyGlow = CreateRect("SkyTopGlow", bg);
            skyGlow.anchorMin = new Vector2(0f, 0.56f);
            skyGlow.anchorMax = new Vector2(1f, 1f);
            skyGlow.offsetMin = new Vector2(-40f, 0f);
            skyGlow.offsetMax = new Vector2(40f, 40f);
            UnityEngine.UI.Image glowImg = skyGlow.gameObject.AddComponent<UnityEngine.UI.Image>();
            glowImg.sprite = cardSprite;
            glowImg.type = UnityEngine.UI.Image.Type.Sliced;
            glowImg.color = CasualPalette.SkyTopGlow;
            glowImg.raycastTarget = false;
        }

        private static void BuildTopHud(Transform parent, Sprite pillSprite, TMP_FontAsset font, SceneUiRefs refs)
        {
            RectTransform hudRoot = CreateRect("TopHudCanvas", parent);
            hudRoot.anchorMin = new Vector2(0f, 1f);
            hudRoot.anchorMax = new Vector2(1f, 1f);
            hudRoot.pivot = new Vector2(0.5f, 1f);
            hudRoot.sizeDelta = new Vector2(0f, 148f);
            hudRoot.anchoredPosition = Vector2.zero;
            hudRoot.gameObject.AddComponent<Canvas>();
            hudRoot.gameObject.AddComponent<UnityEngine.UI.GraphicRaycaster>();

            UnityEngine.UI.HorizontalLayoutGroup row = hudRoot.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            row.padding = new RectOffset(28, 28, 24, 20);
            row.spacing = 18f;
            row.childAlignment = TextAnchor.MiddleCenter;
            row.childControlWidth = true;
            row.childControlHeight = true;
            row.childForceExpandWidth = true;
            row.childForceExpandHeight = true;

            refs.LevelText = CreateHudPill("LevelPill", hudRoot, pillSprite, font, CasualPalette.SunnyGold, "LVL 1", false, out _, out _);
            refs.CoinText = CreateHudPill("CoinPill", hudRoot, pillSprite, font, CasualPalette.SunnyGold, "1,000", true, out refs.CoinPill, out refs.AddCoinButton);
            refs.GemText = CreateHudPill("GemPill", hudRoot, pillSprite, font, CasualPalette.AmethystGem, "50", true, out refs.GemPill, out refs.AddGemButton);
        }

        private static TMP_Text CreateHudPill(
            string name,
            Transform parent,
            Sprite pillSprite,
            TMP_FontAsset font,
            Color badgeColor,
            string initialValue,
            bool includeAddButton,
            out RectTransform pillRect,
            out UnityEngine.UI.Button addButton)
        {
            pillRect = CreateRect(name, parent);
            UnityEngine.UI.Image bg = pillRect.gameObject.AddComponent<UnityEngine.UI.Image>();
            bg.sprite = pillSprite;
            bg.type = UnityEngine.UI.Image.Type.Sliced;
            bg.color = CasualPalette.DarkHudPill;
            bg.raycastTarget = false;

            RectTransform icon = CreateRect("Icon", pillRect);
            icon.anchorMin = new Vector2(0f, 0.5f);
            icon.anchorMax = new Vector2(0f, 0.5f);
            icon.pivot = new Vector2(0f, 0.5f);
            icon.sizeDelta = new Vector2(46f, 46f);
            icon.anchoredPosition = new Vector2(18f, 0f);
            UnityEngine.UI.Image iconImg = icon.gameObject.AddComponent<UnityEngine.UI.Image>();
            iconImg.sprite = pillSprite;
            iconImg.color = badgeColor;
            iconImg.raycastTarget = false;

            RectTransform labelRect = CreateRect("ValueText", pillRect);
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = new Vector2(74f, 6f);
            labelRect.offsetMax = new Vector2(includeAddButton ? -66f : -18f, -6f);
            TMP_Text valueText = CreateLabel(labelRect, font, initialValue, 32f, FontStyles.Bold, CasualPalette.WhiteText, TextAlignmentOptions.MidlineLeft);

            addButton = null;
            if (includeAddButton)
            {
                RectTransform btnRect = CreateRect("AddButton", pillRect);
                btnRect.anchorMin = new Vector2(1f, 0.5f);
                btnRect.anchorMax = new Vector2(1f, 0.5f);
                btnRect.pivot = new Vector2(1f, 0.5f);
                btnRect.sizeDelta = new Vector2(54f, 54f);
                btnRect.anchoredPosition = new Vector2(-12f, 0f);
                UnityEngine.UI.Image btnImg = btnRect.gameObject.AddComponent<UnityEngine.UI.Image>();
                btnImg.sprite = pillSprite;
                btnImg.color = CasualPalette.EmeraldCta;
                addButton = btnRect.gameObject.AddComponent<UnityEngine.UI.Button>();
                addButton.targetGraphic = btnImg;
                btnRect.gameObject.AddComponent<UIButtonJuice>();

                RectTransform plusRect = CreateFullStretch("PlusLabel", btnRect);
                CreateLabel(plusRect, font, "+", 36f, FontStyles.Bold, CasualPalette.WhiteText, TextAlignmentOptions.Center);
            }

            return valueText;
        }

        private static void BuildHomePanel(Transform parent, Sprite cardSprite, Sprite pillSprite, TMP_FontAsset font, SceneUiRefs refs)
        {
            RectTransform panel = CreateSubCanvasPanel("HomePanel", parent, out CanvasGroup group);
            refs.TabPanels[0] = panel.gameObject;
            refs.TabCanvasGroups[0] = group;

            UnityEngine.UI.VerticalLayoutGroup layout = panel.gameObject.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            layout.spacing = 32f;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            BuildHeroBannerCard(panel, cardSprite, pillSprite, font, refs);
            BuildPlayButton(panel, cardSprite, font, refs);
            BuildHomeActionGrid(panel, cardSprite, pillSprite, font, refs);
        }

        private static void BuildHeroBannerCard(Transform parent, Sprite cardSprite, Sprite pillSprite, TMP_FontAsset font, SceneUiRefs refs)
        {
            RectTransform card = CreateBeveledCard("HeroBannerCard", parent, cardSprite, CasualPalette.WarmCreamCard, CasualPalette.CardBevel, 480f, 12f, out RectTransform face);

            RectTransform titleRect = CreateRect("HeroTitle", face);
            titleRect.anchorMin = new Vector2(0f, 1f);
            titleRect.anchorMax = new Vector2(1f, 1f);
            titleRect.pivot = new Vector2(0.5f, 1f);
            titleRect.offsetMin = new Vector2(40f, -108f);
            titleRect.offsetMax = new Vector2(-240f, -34f);
            refs.HeroTitleText = CreateLabel(titleRect, font, "PUZZLE ADVENTURE", 40f, FontStyles.Bold, CasualPalette.DarkInkText, TextAlignmentOptions.MidlineLeft);

            RectTransform badge = CreateRect("LevelBadge", face);
            badge.anchorMin = new Vector2(1f, 1f);
            badge.anchorMax = new Vector2(1f, 1f);
            badge.pivot = new Vector2(1f, 1f);
            badge.sizeDelta = new Vector2(196f, 64f);
            badge.anchoredPosition = new Vector2(-36f, -38f);
            UnityEngine.UI.Image badgeImg = badge.gameObject.AddComponent<UnityEngine.UI.Image>();
            badgeImg.sprite = pillSprite;
            badgeImg.type = UnityEngine.UI.Image.Type.Sliced;
            badgeImg.color = CasualPalette.SunnyGold;
            badgeImg.raycastTarget = false;
            refs.HeroLevelBadgeText = CreateLabel(CreateFullStretch("Label", badge), font, "LEVEL 1", 26f, FontStyles.Bold, CasualPalette.DarkInkText, TextAlignmentOptions.Center);

            RectTransform subRect = CreateRect("HeroSubtitle", face);
            subRect.anchorMin = new Vector2(0f, 1f);
            subRect.anchorMax = new Vector2(1f, 1f);
            subRect.pivot = new Vector2(0.5f, 1f);
            subRect.offsetMin = new Vector2(40f, -168f);
            subRect.offsetMax = new Vector2(-40f, -112f);
            CreateLabel(subRect, font, "Complete puzzles to fill your chest bar!", 28f, FontStyles.Normal, CasualPalette.SecondaryInk, TextAlignmentOptions.MidlineLeft);

            RectTransform track = CreateRect("ProgressBarTrack", face);
            track.anchorMin = new Vector2(0f, 0.5f);
            track.anchorMax = new Vector2(1f, 0.5f);
            track.offsetMin = new Vector2(40f, -44f);
            track.offsetMax = new Vector2(-40f, 20f);
            UnityEngine.UI.Image trackImg = track.gameObject.AddComponent<UnityEngine.UI.Image>();
            trackImg.sprite = pillSprite;
            trackImg.type = UnityEngine.UI.Image.Type.Sliced;
            trackImg.color = CasualPalette.DarkHudPill;
            trackImg.raycastTarget = false;

            RectTransform fillRect = CreateFullStretch("ProgressFill", track);
            fillRect.offsetMin = new Vector2(6f, 6f);
            fillRect.offsetMax = new Vector2(-6f, -6f);
            UnityEngine.UI.Image fillImg = fillRect.gameObject.AddComponent<UnityEngine.UI.Image>();
            fillImg.sprite = pillSprite;
            fillImg.type = UnityEngine.UI.Image.Type.Filled;
            fillImg.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            fillImg.fillOrigin = 0;
            fillImg.fillAmount = 0.35f;
            fillImg.color = CasualPalette.EmeraldCta;
            fillImg.raycastTarget = false;
            refs.ProgressFillImage = fillImg;

            refs.ProgressPercentText = CreateLabel(CreateFullStretch("PercentLabel", track), font, "35%", 30f, FontStyles.Bold, CasualPalette.WhiteText, TextAlignmentOptions.Center);

            RectTransform boostBtnRect = CreateRect("ProgressBoostButton", face);
            boostBtnRect.anchorMin = new Vector2(0.5f, 0f);
            boostBtnRect.anchorMax = new Vector2(0.5f, 0f);
            boostBtnRect.pivot = new Vector2(0.5f, 0f);
            boostBtnRect.sizeDelta = new Vector2(440f, 96f);
            boostBtnRect.anchoredPosition = new Vector2(0f, 36f);
            refs.ProgressBoostButton = SetupBeveledButton(boostBtnRect, pillSprite, font, "+25% PROGRESS", 30f, CasualPalette.SunnyGold, CasualPalette.SunnyGoldBevel, CasualPalette.DarkInkText, 8f, out _);
        }

        private static void BuildPlayButton(Transform parent, Sprite cardSprite, TMP_FontAsset font, SceneUiRefs refs)
        {
            RectTransform playRect = CreateRect("PlayButton", parent);
            UnityEngine.UI.LayoutElement le = playRect.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            le.preferredHeight = 184f;
            refs.PlayButtonRect = playRect;
            refs.PlayButton = SetupBeveledButton(playRect, cardSprite, font, "PLAY", 58f, CasualPalette.EmeraldCta, CasualPalette.EmeraldBevel, CasualPalette.WhiteText, 16f, out refs.PlayButtonLabel);
        }

        private static void BuildHomeActionGrid(Transform parent, Sprite cardSprite, Sprite pillSprite, TMP_FontAsset font, SceneUiRefs refs)
        {
            RectTransform gridRect = CreateRect("ActionCardsGrid", parent);
            UnityEngine.UI.LayoutElement le = gridRect.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            le.preferredHeight = 620f;

            UnityEngine.UI.GridLayoutGroup grid = gridRect.gameObject.AddComponent<UnityEngine.UI.GridLayoutGroup>();
            grid.constraint = UnityEngine.UI.GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;
            grid.cellSize = new Vector2(486f, 290f);
            grid.spacing = new Vector2(36f, 36f);
            grid.childAlignment = TextAnchor.UpperCenter;

            refs.DailyRewardCardButton = CreateActionCard(
                "DailyCheckInCard",
                gridRect,
                cardSprite,
                pillSprite,
                font,
                "DAILY",
                "Daily Reward",
                "Claim +100 Coins",
                CasualPalette.SunnyGold,
                out refs.DailyRewardCardLabel,
                out _);

            refs.SpecialDealCardButton = CreateActionCard(
                "SpecialDealCard",
                gridRect,
                cardSprite,
                pillSprite,
                font,
                "HOT",
                "Special Deal",
                "+50 Gems & Coins",
                CasualPalette.CoralAccent,
                out _,
                out _);

            refs.PopupQueueCardButton = CreateActionCard(
                "PopupQueueCard",
                gridRect,
                cardSprite,
                pillSprite,
                font,
                "QUEUE",
                "Popup Queue (x3)",
                "3 priority modals",
                CasualPalette.AmethystGem,
                out _,
                out _);

            refs.ErrorShakeCardButton = CreateActionCard(
                "ErrorShakeCard",
                gridRect,
                cardSprite,
                pillSprite,
                font,
                "SHAKE",
                "Error Shake",
                "Test feedback + toast",
                CasualPalette.CoralAccent,
                out _,
                out refs.ErrorShakeCardRect);
        }

        private static UnityEngine.UI.Button CreateActionCard(
            string name,
            Transform parent,
            Sprite cardSprite,
            Sprite pillSprite,
            TMP_FontAsset font,
            string tagText,
            string title,
            string subtitle,
            Color tagColor,
            out TMP_Text titleLabel,
            out RectTransform cardRect)
        {
            cardRect = CreateRect(name, parent);
            UnityEngine.UI.Image bevel = cardRect.gameObject.AddComponent<UnityEngine.UI.Image>();
            bevel.sprite = cardSprite;
            bevel.type = UnityEngine.UI.Image.Type.Sliced;
            bevel.color = CasualPalette.CardBevel;

            RectTransform face = CreateFullStretch("Face", cardRect);
            face.offsetMin = new Vector2(0f, 12f);
            UnityEngine.UI.Image faceImg = face.gameObject.AddComponent<UnityEngine.UI.Image>();
            faceImg.sprite = cardSprite;
            faceImg.type = UnityEngine.UI.Image.Type.Sliced;
            faceImg.color = CasualPalette.WarmCreamCard;
            faceImg.raycastTarget = false;

            UnityEngine.UI.Button button = cardRect.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = bevel;
            cardRect.gameObject.AddComponent<UIButtonJuice>();

            RectTransform badge = CreateRect("Badge", face);
            badge.anchorMin = new Vector2(0f, 1f);
            badge.anchorMax = new Vector2(0f, 1f);
            badge.pivot = new Vector2(0f, 1f);
            badge.sizeDelta = new Vector2(148f, 52f);
            badge.anchoredPosition = new Vector2(28f, -28f);
            UnityEngine.UI.Image badgeImg = badge.gameObject.AddComponent<UnityEngine.UI.Image>();
            badgeImg.sprite = pillSprite;
            badgeImg.type = UnityEngine.UI.Image.Type.Sliced;
            badgeImg.color = tagColor;
            badgeImg.raycastTarget = false;
            CreateLabel(CreateFullStretch("TagLabel", badge), font, tagText, 24f, FontStyles.Bold, CasualPalette.WhiteText, TextAlignmentOptions.Center);

            RectTransform titleRect = CreateRect("Title", face);
            titleRect.anchorMin = new Vector2(0f, 0.5f);
            titleRect.anchorMax = new Vector2(1f, 0.5f);
            titleRect.offsetMin = new Vector2(28f, -34f);
            titleRect.offsetMax = new Vector2(-28f, 24f);
            titleLabel = CreateLabel(titleRect, font, title, 34f, FontStyles.Bold, CasualPalette.DarkInkText, TextAlignmentOptions.MidlineLeft);

            RectTransform subRect = CreateRect("Subtitle", face);
            subRect.anchorMin = new Vector2(0f, 0f);
            subRect.anchorMax = new Vector2(1f, 0f);
            subRect.offsetMin = new Vector2(28f, 28f);
            subRect.offsetMax = new Vector2(-28f, 84f);
            CreateLabel(subRect, font, subtitle, 25f, FontStyles.Normal, CasualPalette.SecondaryInk, TextAlignmentOptions.MidlineLeft);

            return button;
        }

        private static void BuildShopPanel(Transform parent, Sprite cardSprite, Sprite pillSprite, TMP_FontAsset font, SceneUiRefs refs)
        {
            RectTransform panel = CreateSubCanvasPanel("ShopPanel", parent, out CanvasGroup group);
            refs.TabPanels[1] = panel.gameObject;
            refs.TabCanvasGroups[1] = group;

            UnityEngine.UI.VerticalLayoutGroup layout = panel.gameObject.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            layout.spacing = 28f;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            RectTransform headerRect = CreateRect("ShopHeader", panel);
            headerRect.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().preferredHeight = 76f;
            refs.ShopHeaderText = CreateLabel(headerRect, font, "SHOP", 48f, FontStyles.Bold, CasualPalette.WhiteText, TextAlignmentOptions.MidlineLeft);

            refs.ExchangeGemToCoinButton = CreateShopOfferCard(
                "ExchangeOfferCard",
                panel,
                cardSprite,
                pillSprite,
                font,
                "500",
                CasualPalette.SunnyGold,
                "500 Coins Pack",
                "Exchange 10 Gems -> 500 Coins",
                "10 GEMS",
                CasualPalette.AmethystGem,
                CasualPalette.AmethystBevel,
                out refs.ExchangeCardRect,
                out _,
                out _);

            refs.BuyGemsButton = CreateShopOfferCard(
                "GemPackOfferCard",
                panel,
                cardSprite,
                pillSprite,
                font,
                "+100",
                CasualPalette.AmethystGem,
                "Gem Pack +100",
                "Instant hard currency boost",
                "$1.99",
                CasualPalette.EmeraldCta,
                CasualPalette.EmeraldBevel,
                out refs.BuyGemsCardRect,
                out _,
                out _);

            refs.RemoveAdsButton = CreateShopOfferCard(
                "RemoveAdsOfferCard",
                panel,
                cardSprite,
                pillSprite,
                font,
                "NO AD",
                CasualPalette.CoralAccent,
                "Remove Ads",
                "Disable interstitial ads forever",
                "$4.99",
                CasualPalette.SunnyGold,
                CasualPalette.SunnyGoldBevel,
                out _,
                out refs.RemoveAdsTitleText,
                out refs.RemoveAdsPriceText);

            RectTransform restoreRect = CreateRect("RestorePurchasesButton", panel);
            restoreRect.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().preferredHeight = 112f;
            refs.RestorePurchasesButton = SetupBeveledButton(
                restoreRect,
                pillSprite,
                font,
                "Restore Purchases",
                32f,
                CasualPalette.DarkHudPill,
                CasualPalette.BackdropDeepBlue,
                CasualPalette.WhiteText,
                8f,
                out refs.RestorePurchasesLabel);

            panel.gameObject.SetActive(false);
        }

        private static UnityEngine.UI.Button CreateShopOfferCard(
            string name,
            Transform parent,
            Sprite cardSprite,
            Sprite pillSprite,
            TMP_FontAsset font,
            string iconText,
            Color iconColor,
            string title,
            string subtitle,
            string priceText,
            Color ctaColor,
            Color ctaBevelColor,
            out RectTransform cardRect,
            out TMP_Text titleLabel,
            out TMP_Text priceLabel)
        {
            cardRect = CreateBeveledCard(name, parent, cardSprite, CasualPalette.WarmCreamCard, CasualPalette.CardBevel, 240f, 12f, out RectTransform face);

            RectTransform icon = CreateRect("IconBadge", face);
            icon.anchorMin = new Vector2(0f, 0.5f);
            icon.anchorMax = new Vector2(0f, 0.5f);
            icon.pivot = new Vector2(0f, 0.5f);
            icon.sizeDelta = new Vector2(128f, 128f);
            icon.anchoredPosition = new Vector2(32f, 0f);
            UnityEngine.UI.Image iconImg = icon.gameObject.AddComponent<UnityEngine.UI.Image>();
            iconImg.sprite = cardSprite;
            iconImg.type = UnityEngine.UI.Image.Type.Sliced;
            iconImg.color = iconColor;
            iconImg.raycastTarget = false;
            CreateLabel(CreateFullStretch("IconLabel", icon), font, iconText, 30f, FontStyles.Bold, CasualPalette.WhiteText, TextAlignmentOptions.Center);

            RectTransform titleRect = CreateRect("Title", face);
            titleRect.anchorMin = new Vector2(0f, 0.5f);
            titleRect.anchorMax = new Vector2(1f, 0.5f);
            titleRect.offsetMin = new Vector2(184f, 6f);
            titleRect.offsetMax = new Vector2(-296f, 66f);
            titleLabel = CreateLabel(titleRect, font, title, 36f, FontStyles.Bold, CasualPalette.DarkInkText, TextAlignmentOptions.MidlineLeft);

            RectTransform subRect = CreateRect("Subtitle", face);
            subRect.anchorMin = new Vector2(0f, 0.5f);
            subRect.anchorMax = new Vector2(1f, 0.5f);
            subRect.offsetMin = new Vector2(184f, -58f);
            subRect.offsetMax = new Vector2(-296f, 0f);
            CreateLabel(subRect, font, subtitle, 25f, FontStyles.Normal, CasualPalette.SecondaryInk, TextAlignmentOptions.MidlineLeft);

            RectTransform ctaRect = CreateRect("BuyButton", face);
            ctaRect.anchorMin = new Vector2(1f, 0.5f);
            ctaRect.anchorMax = new Vector2(1f, 0.5f);
            ctaRect.pivot = new Vector2(1f, 0.5f);
            ctaRect.sizeDelta = new Vector2(248f, 108f);
            ctaRect.anchoredPosition = new Vector2(-32f, 0f);
            Color textColor = ctaColor == CasualPalette.SunnyGold ? CasualPalette.DarkInkText : CasualPalette.WhiteText;
            return SetupBeveledButton(ctaRect, pillSprite, font, priceText, 30f, ctaColor, ctaBevelColor, textColor, 8f, out priceLabel);
        }

        private static void BuildSettingsPanel(Transform parent, Sprite cardSprite, Sprite pillSprite, TMP_FontAsset font, SceneUiRefs refs)
        {
            RectTransform panel = CreateSubCanvasPanel("SettingsPanel", parent, out CanvasGroup group);
            refs.TabPanels[2] = panel.gameObject;
            refs.TabCanvasGroups[2] = group;

            UnityEngine.UI.VerticalLayoutGroup layout = panel.gameObject.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            layout.spacing = 28f;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            RectTransform headerRect = CreateRect("SettingsHeader", panel);
            headerRect.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().preferredHeight = 76f;
            refs.SettingsHeaderText = CreateLabel(headerRect, font, "SETTINGS", 48f, FontStyles.Bold, CasualPalette.WhiteText, TextAlignmentOptions.MidlineLeft);

            CreateBeveledCard("SettingsCard", panel, cardSprite, CasualPalette.WarmCreamCard, CasualPalette.CardBevel, 940f, 12f, out RectTransform face);

            UnityEngine.UI.VerticalLayoutGroup cardLayout = face.gameObject.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            cardLayout.padding = new RectOffset(40, 40, 40, 40);
            cardLayout.spacing = 32f;
            cardLayout.childAlignment = TextAnchor.UpperCenter;
            cardLayout.childControlWidth = true;
            cardLayout.childControlHeight = true;
            cardLayout.childForceExpandWidth = true;
            cardLayout.childForceExpandHeight = false;

            CreateAudioSettingRow("MusicRow", face, pillSprite, font, "Music", out refs.MusicLabel, out refs.MusicToggle, out refs.MusicSlider);
            CreateAudioSettingRow("SfxRow", face, pillSprite, font, "Sound Effects", out refs.SfxLabel, out refs.SfxToggle, out refs.SfxSlider);
            CreateToggleOnlyRow("HapticsRow", face, pillSprite, font, "Haptics", out refs.HapticsLabel, out refs.HapticsToggle);
            CreateLanguageRow(face, pillSprite, font, out refs.LanguageLabel, out refs.LanguageValueText, out refs.LanguageButton);

            RectTransform privacyRect = CreateRect("PrivacyButton", face);
            privacyRect.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().preferredHeight = 112f;
            refs.PrivacyButton = SetupBeveledButton(
                privacyRect,
                pillSprite,
                font,
                "Privacy Options",
                32f,
                CasualPalette.AmethystGem,
                CasualPalette.AmethystBevel,
                CasualPalette.WhiteText,
                8f,
                out refs.PrivacyButtonLabel);

            panel.gameObject.SetActive(false);
        }

        private static void CreateAudioSettingRow(
            string name,
            Transform parent,
            Sprite pillSprite,
            TMP_FontAsset font,
            string title,
            out TMP_Text label,
            out UnityEngine.UI.Toggle toggle,
            out UnityEngine.UI.Slider slider)
        {
            RectTransform row = CreateRect(name, parent);
            row.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().preferredHeight = 152f;

            RectTransform labelRect = CreateRect("Label", row);
            labelRect.anchorMin = new Vector2(0f, 1f);
            labelRect.anchorMax = new Vector2(1f, 1f);
            labelRect.offsetMin = new Vector2(0f, -64f);
            labelRect.offsetMax = new Vector2(-132f, 0f);
            label = CreateLabel(labelRect, font, title, 34f, FontStyles.Bold, CasualPalette.DarkInkText, TextAlignmentOptions.MidlineLeft);

            toggle = CreateStylizedToggle("Toggle", row, pillSprite, new Vector2(0f, -6f));
            slider = CreateStylizedSlider("Slider", row, pillSprite);
        }

        private static void CreateToggleOnlyRow(
            string name,
            Transform parent,
            Sprite pillSprite,
            TMP_FontAsset font,
            string title,
            out TMP_Text label,
            out UnityEngine.UI.Toggle toggle)
        {
            RectTransform row = CreateRect(name, parent);
            row.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().preferredHeight = 84f;

            RectTransform labelRect = CreateRect("Label", row);
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = new Vector2(-132f, 0f);
            label = CreateLabel(labelRect, font, title, 34f, FontStyles.Bold, CasualPalette.DarkInkText, TextAlignmentOptions.MidlineLeft);

            toggle = CreateStylizedToggle("Toggle", row, pillSprite, new Vector2(0f, -12f));
        }

        private static void CreateLanguageRow(
            Transform parent,
            Sprite pillSprite,
            TMP_FontAsset font,
            out TMP_Text label,
            out TMP_Text valueText,
            out UnityEngine.UI.Button button)
        {
            RectTransform row = CreateRect("LanguageRow", parent);
            row.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().preferredHeight = 104f;

            RectTransform labelRect = CreateRect("Label", row);
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = new Vector2(-280f, 0f);
            label = CreateLabel(labelRect, font, "Language", 34f, FontStyles.Bold, CasualPalette.DarkInkText, TextAlignmentOptions.MidlineLeft);

            RectTransform btnRect = CreateRect("LanguageButton", row);
            btnRect.anchorMin = new Vector2(1f, 0.5f);
            btnRect.anchorMax = new Vector2(1f, 0.5f);
            btnRect.pivot = new Vector2(1f, 0.5f);
            btnRect.sizeDelta = new Vector2(248f, 88f);
            btnRect.anchoredPosition = Vector2.zero;
            button = SetupBeveledButton(
                btnRect,
                pillSprite,
                font,
                "< EN >",
                30f,
                CasualPalette.SunnyGold,
                CasualPalette.SunnyGoldBevel,
                CasualPalette.DarkInkText,
                6f,
                out valueText);
        }

        private static UnityEngine.UI.Toggle CreateStylizedToggle(string name, Transform parent, Sprite pillSprite, Vector2 topRightOffset)
        {
            RectTransform root = CreateRect(name, parent);
            root.anchorMin = new Vector2(1f, 1f);
            root.anchorMax = new Vector2(1f, 1f);
            root.pivot = new Vector2(1f, 1f);
            root.sizeDelta = new Vector2(116f, 60f);
            root.anchoredPosition = topRightOffset;

            UnityEngine.UI.Image bg = root.gameObject.AddComponent<UnityEngine.UI.Image>();
            bg.sprite = pillSprite;
            bg.type = UnityEngine.UI.Image.Type.Sliced;
            bg.color = CasualPalette.CardBevel;

            RectTransform checkRect = CreateFullStretch("Checkmark", root);
            UnityEngine.UI.Image checkImg = checkRect.gameObject.AddComponent<UnityEngine.UI.Image>();
            checkImg.sprite = pillSprite;
            checkImg.type = UnityEngine.UI.Image.Type.Sliced;
            checkImg.color = CasualPalette.EmeraldCta;
            checkImg.raycastTarget = false;

            RectTransform knob = CreateRect("Knob", root);
            knob.anchorMin = new Vector2(1f, 0.5f);
            knob.anchorMax = new Vector2(1f, 0.5f);
            knob.pivot = new Vector2(1f, 0.5f);
            knob.sizeDelta = new Vector2(44f, 44f);
            knob.anchoredPosition = new Vector2(-8f, 0f);
            UnityEngine.UI.Image knobImg = knob.gameObject.AddComponent<UnityEngine.UI.Image>();
            knobImg.sprite = pillSprite;
            knobImg.color = CasualPalette.WhiteText;
            knobImg.raycastTarget = false;

            UnityEngine.UI.Toggle toggle = root.gameObject.AddComponent<UnityEngine.UI.Toggle>();
            toggle.targetGraphic = bg;
            toggle.graphic = checkImg;
            toggle.isOn = true;
            return toggle;
        }

        private static UnityEngine.UI.Slider CreateStylizedSlider(string name, Transform parent, Sprite pillSprite)
        {
            RectTransform root = CreateRect(name, parent);
            root.anchorMin = new Vector2(0f, 0f);
            root.anchorMax = new Vector2(1f, 0f);
            root.pivot = new Vector2(0.5f, 0f);
            root.offsetMin = new Vector2(0f, 8f);
            root.offsetMax = new Vector2(0f, 64f);

            RectTransform track = CreateRect("Background", root);
            track.anchorMin = new Vector2(0f, 0.5f);
            track.anchorMax = new Vector2(1f, 0.5f);
            track.sizeDelta = new Vector2(0f, 24f);
            UnityEngine.UI.Image trackImg = track.gameObject.AddComponent<UnityEngine.UI.Image>();
            trackImg.sprite = pillSprite;
            trackImg.type = UnityEngine.UI.Image.Type.Sliced;
            trackImg.color = CasualPalette.CardBevel;
            trackImg.raycastTarget = false;

            RectTransform fillArea = CreateRect("FillArea", root);
            fillArea.anchorMin = new Vector2(0f, 0.5f);
            fillArea.anchorMax = new Vector2(1f, 0.5f);
            fillArea.sizeDelta = new Vector2(-24f, 24f);

            RectTransform fill = CreateFullStretch("Fill", fillArea);
            UnityEngine.UI.Image fillImg = fill.gameObject.AddComponent<UnityEngine.UI.Image>();
            fillImg.sprite = pillSprite;
            fillImg.type = UnityEngine.UI.Image.Type.Sliced;
            fillImg.color = CasualPalette.EmeraldCta;
            fillImg.raycastTarget = false;

            RectTransform handleArea = CreateRect("HandleSlideArea", root);
            handleArea.anchorMin = new Vector2(0f, 0.5f);
            handleArea.anchorMax = new Vector2(1f, 0.5f);
            handleArea.sizeDelta = new Vector2(-48f, 48f);

            RectTransform handle = CreateRect("Handle", handleArea);
            handle.sizeDelta = new Vector2(48f, 0f);
            UnityEngine.UI.Image handleImg = handle.gameObject.AddComponent<UnityEngine.UI.Image>();
            handleImg.sprite = pillSprite;
            handleImg.color = CasualPalette.SunnyGold;

            UnityEngine.UI.Slider slider = root.gameObject.AddComponent<UnityEngine.UI.Slider>();
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = handleImg;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = 0.8f;
            return slider;
        }

        private static void BuildBottomTabBar(Transform parent, Sprite pillSprite, TMP_FontAsset font, SceneUiRefs refs)
        {
            RectTransform barRoot = CreateRect("BottomTabBarCanvas", parent);
            barRoot.anchorMin = new Vector2(0f, 0f);
            barRoot.anchorMax = new Vector2(1f, 0f);
            barRoot.pivot = new Vector2(0.5f, 0f);
            barRoot.sizeDelta = new Vector2(0f, 176f);
            barRoot.anchoredPosition = Vector2.zero;
            barRoot.gameObject.AddComponent<Canvas>();
            barRoot.gameObject.AddComponent<UnityEngine.UI.GraphicRaycaster>();

            RectTransform bg = CreateRect("BottomBarBg", barRoot);
            bg.anchorMin = new Vector2(0f, 0f);
            bg.anchorMax = new Vector2(1f, 1f);
            bg.offsetMin = new Vector2(32f, 24f);
            bg.offsetMax = new Vector2(-32f, -24f);
            UnityEngine.UI.Image bgImg = bg.gameObject.AddComponent<UnityEngine.UI.Image>();
            bgImg.sprite = pillSprite;
            bgImg.type = UnityEngine.UI.Image.Type.Sliced;
            bgImg.color = CasualPalette.DarkHudPill;
            bgImg.raycastTarget = false;

            RectTransform indicator = CreateRect("TabIndicator", bg);
            indicator.anchorMin = new Vector2(0.5f, 0.5f);
            indicator.anchorMax = new Vector2(0.5f, 0.5f);
            indicator.pivot = new Vector2(0.5f, 0.5f);
            indicator.sizeDelta = new Vector2(312f, 96f);
            indicator.anchoredPosition = new Vector2(-328f, 0f);
            UnityEngine.UI.Image indImg = indicator.gameObject.AddComponent<UnityEngine.UI.Image>();
            indImg.sprite = pillSprite;
            indImg.type = UnityEngine.UI.Image.Type.Sliced;
            indImg.color = CasualPalette.SunnyGold;
            indImg.raycastTarget = false;
            refs.TabIndicator = indicator;

            string[] tabNames = { "Home", "Shop", "Settings" };
            float[] tabX = { -328f, 0f, 328f };

            for (int i = 0; i < 3; i++)
            {
                RectTransform tabRect = CreateRect($"{tabNames[i]}TabButton", bg);
                tabRect.anchorMin = new Vector2(0.5f, 0.5f);
                tabRect.anchorMax = new Vector2(0.5f, 0.5f);
                tabRect.pivot = new Vector2(0.5f, 0.5f);
                tabRect.sizeDelta = new Vector2(312f, 96f);
                tabRect.anchoredPosition = new Vector2(tabX[i], 0f);

                UnityEngine.UI.Image hitArea = tabRect.gameObject.AddComponent<UnityEngine.UI.Image>();
                hitArea.color = Color.clear;
                hitArea.canvasRenderer.cullTransparentMesh = true;

                UnityEngine.UI.Button btn = tabRect.gameObject.AddComponent<UnityEngine.UI.Button>();
                btn.targetGraphic = hitArea;
                tabRect.gameObject.AddComponent<UIButtonJuice>();

                TMP_Text lbl = CreateLabel(
                    CreateFullStretch("Label", tabRect),
                    font,
                    tabNames[i],
                    32f,
                    FontStyles.Bold,
                    i == 0 ? CasualPalette.DarkInkText : CasualPalette.WhiteText,
                    TextAlignmentOptions.Center);

                refs.TabButtons[i] = btn;
                refs.TabButtonLabels[i] = lbl;
            }
        }

        private static void BuildToastBanner(Transform parent, Sprite pillSprite, TMP_FontAsset font, SceneUiRefs refs)
        {
            RectTransform toast = CreateRect("ToastBanner", parent);
            toast.anchorMin = new Vector2(0.5f, 0f);
            toast.anchorMax = new Vector2(0.5f, 0f);
            toast.pivot = new Vector2(0.5f, 0f);
            toast.sizeDelta = new Vector2(780f, 88f);
            toast.anchoredPosition = new Vector2(0f, 200f);

            UnityEngine.UI.Image bg = toast.gameObject.AddComponent<UnityEngine.UI.Image>();
            bg.sprite = pillSprite;
            bg.type = UnityEngine.UI.Image.Type.Sliced;
            bg.color = CasualPalette.DarkHudPill;
            bg.raycastTarget = false;

            CanvasGroup cg = toast.gameObject.AddComponent<CanvasGroup>();
            cg.alpha = 0f;
            cg.interactable = false;
            cg.blocksRaycasts = false;

            refs.ToastRect = toast;
            refs.ToastCanvasGroup = cg;
            refs.ToastText = CreateLabel(CreateFullStretch("ToastText", toast), font, string.Empty, 30f, FontStyles.Bold, CasualPalette.SunnyGold, TextAlignmentOptions.Center);
        }

        private static void BuildPopupOverlay(Transform parent, Sprite cardSprite, Sprite pillSprite, TMP_FontAsset font, SceneUiRefs refs)
        {
            RectTransform overlay = CreateFullStretch("PopupOverlayCanvas", parent);
            Canvas popupCanvas = overlay.gameObject.AddComponent<Canvas>();
            popupCanvas.overrideSorting = true;
            popupCanvas.sortingOrder = 50;
            overlay.gameObject.AddComponent<UnityEngine.UI.GraphicRaycaster>();

            RectTransform backdrop = CreateFullStretch("Backdrop", overlay);
            UnityEngine.UI.Image dimImg = backdrop.gameObject.AddComponent<UnityEngine.UI.Image>();
            dimImg.color = CasualPalette.DimBackdrop;
            CanvasGroup backdropGroup = backdrop.gameObject.AddComponent<CanvasGroup>();

            RectTransform card = CreateRect("PopupCard", overlay);
            card.anchorMin = new Vector2(0.5f, 0.5f);
            card.anchorMax = new Vector2(0.5f, 0.5f);
            card.pivot = new Vector2(0.5f, 0.5f);
            card.sizeDelta = new Vector2(860f, 680f);
            card.anchoredPosition = Vector2.zero;

            UnityEngine.UI.Image cardBevel = card.gameObject.AddComponent<UnityEngine.UI.Image>();
            cardBevel.sprite = cardSprite;
            cardBevel.type = UnityEngine.UI.Image.Type.Sliced;
            cardBevel.color = CasualPalette.CardBevel;

            RectTransform face = CreateFullStretch("Face", card);
            face.offsetMin = new Vector2(0f, 14f);
            UnityEngine.UI.Image faceImg = face.gameObject.AddComponent<UnityEngine.UI.Image>();
            faceImg.sprite = cardSprite;
            faceImg.type = UnityEngine.UI.Image.Type.Sliced;
            faceImg.color = CasualPalette.WarmCreamCard;
            faceImg.raycastTarget = false;

            RectTransform ribbon = CreateRect("HeaderRibbon", face);
            ribbon.anchorMin = new Vector2(0f, 1f);
            ribbon.anchorMax = new Vector2(1f, 1f);
            ribbon.pivot = new Vector2(0.5f, 1f);
            ribbon.sizeDelta = new Vector2(0f, 128f);
            ribbon.anchoredPosition = Vector2.zero;
            UnityEngine.UI.Image ribbonImg = ribbon.gameObject.AddComponent<UnityEngine.UI.Image>();
            ribbonImg.sprite = cardSprite;
            ribbonImg.type = UnityEngine.UI.Image.Type.Sliced;
            ribbonImg.color = CasualPalette.SunnyGold;
            ribbonImg.raycastTarget = false;

            RectTransform titleRect = CreateFullStretch("PopupTitle", ribbon);
            titleRect.offsetMin = new Vector2(40f, 0f);
            titleRect.offsetMax = new Vector2(-116f, 0f);
            refs.PopupTitleText = CreateLabel(titleRect, font, "Daily Reward", 42f, FontStyles.Bold, CasualPalette.WhiteText, TextAlignmentOptions.MidlineLeft);

            RectTransform closeRect = CreateRect("CloseButton", ribbon);
            closeRect.anchorMin = new Vector2(1f, 0.5f);
            closeRect.anchorMax = new Vector2(1f, 0.5f);
            closeRect.pivot = new Vector2(1f, 0.5f);
            closeRect.sizeDelta = new Vector2(78f, 78f);
            closeRect.anchoredPosition = new Vector2(-24f, 0f);
            UnityEngine.UI.Image closeImg = closeRect.gameObject.AddComponent<UnityEngine.UI.Image>();
            closeImg.sprite = pillSprite;
            closeImg.color = CasualPalette.CoralAccent;
            UnityEngine.UI.Button closeBtn = closeRect.gameObject.AddComponent<UnityEngine.UI.Button>();
            closeBtn.targetGraphic = closeImg;
            closeRect.gameObject.AddComponent<UIButtonJuice>();
            CreateLabel(CreateFullStretch("CloseLabel", closeRect), font, "X", 36f, FontStyles.Bold, CasualPalette.WhiteText, TextAlignmentOptions.Center);

            RectTransform bodyRect = CreateRect("PopupBody", face);
            bodyRect.anchorMin = Vector2.zero;
            bodyRect.anchorMax = Vector2.one;
            bodyRect.offsetMin = new Vector2(56f, 196f);
            bodyRect.offsetMax = new Vector2(-56f, -152f);
            refs.PopupBodyText = CreateLabel(bodyRect, font, "Popup body message.", 32f, FontStyles.Normal, CasualPalette.DarkInkText, TextAlignmentOptions.Center);
            refs.PopupBodyText.textWrappingMode = TextWrappingModes.Normal;

            RectTransform primaryRect = CreateRect("PrimaryButton", face);
            primaryRect.anchorMin = new Vector2(0.5f, 0f);
            primaryRect.anchorMax = new Vector2(0.5f, 0f);
            primaryRect.pivot = new Vector2(0.5f, 0f);
            primaryRect.sizeDelta = new Vector2(520f, 120f);
            primaryRect.anchoredPosition = new Vector2(0f, 44f);
            refs.PopupPrimaryButton = SetupBeveledButton(
                primaryRect,
                pillSprite,
                font,
                "CLAIM",
                38f,
                CasualPalette.EmeraldCta,
                CasualPalette.EmeraldBevel,
                CasualPalette.WhiteText,
                10f,
                out refs.PopupPrimaryLabel);

            refs.PopupOverlayRoot = overlay.gameObject;
            refs.PopupBackdropCanvasGroup = backdropGroup;
            refs.PopupCardRect = card;
            refs.PopupHeaderRibbon = ribbonImg;
            refs.PopupCloseButton = closeBtn;

            overlay.gameObject.SetActive(false);
        }

        private static RectTransform CreateSubCanvasPanel(string name, Transform parent, out CanvasGroup group)
        {
            RectTransform panel = CreateFullStretch(name, parent);
            panel.gameObject.AddComponent<Canvas>();
            panel.gameObject.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            group = panel.gameObject.AddComponent<CanvasGroup>();
            return panel;
        }

        private static RectTransform CreateBeveledCard(
            string name,
            Transform parent,
            Sprite cardSprite,
            Color faceColor,
            Color bevelColor,
            float preferredHeight,
            float bevelHeight,
            out RectTransform face)
        {
            RectTransform card = CreateRect(name, parent);
            card.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().preferredHeight = preferredHeight;

            UnityEngine.UI.Image bevel = card.gameObject.AddComponent<UnityEngine.UI.Image>();
            bevel.sprite = cardSprite;
            bevel.type = UnityEngine.UI.Image.Type.Sliced;
            bevel.color = bevelColor;
            bevel.raycastTarget = false;

            face = CreateFullStretch("Face", card);
            face.offsetMin = new Vector2(0f, bevelHeight);
            UnityEngine.UI.Image faceImg = face.gameObject.AddComponent<UnityEngine.UI.Image>();
            faceImg.sprite = cardSprite;
            faceImg.type = UnityEngine.UI.Image.Type.Sliced;
            faceImg.color = faceColor;
            faceImg.raycastTarget = false;

            return card;
        }

        private static UnityEngine.UI.Button SetupBeveledButton(
            RectTransform rect,
            Sprite sprite,
            TMP_FontAsset font,
            string text,
            float fontSize,
            Color faceColor,
            Color bevelColor,
            Color textColor,
            float bevelHeight,
            out TMP_Text label)
        {
            UnityEngine.UI.Image bevelImg = rect.gameObject.AddComponent<UnityEngine.UI.Image>();
            bevelImg.sprite = sprite;
            bevelImg.type = UnityEngine.UI.Image.Type.Sliced;
            bevelImg.color = bevelColor;

            RectTransform face = CreateFullStretch("Face", rect);
            face.offsetMin = new Vector2(0f, bevelHeight);
            UnityEngine.UI.Image faceImg = face.gameObject.AddComponent<UnityEngine.UI.Image>();
            faceImg.sprite = sprite;
            faceImg.type = UnityEngine.UI.Image.Type.Sliced;
            faceImg.color = faceColor;
            faceImg.raycastTarget = false;

            UnityEngine.UI.Button btn = rect.gameObject.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = bevelImg;
            rect.gameObject.AddComponent<UIButtonJuice>();

            label = CreateLabel(CreateFullStretch("Label", face), font, text, fontSize, FontStyles.Bold, textColor, TextAlignmentOptions.Center);
            return btn;
        }

        private static TMP_Text CreateLabel(
            RectTransform rect,
            TMP_FontAsset font,
            string text,
            float fontSize,
            FontStyles style,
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
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.raycastTarget = false;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.overflowMode = TextOverflowModes.Ellipsis;
            return tmp;
        }

        private static RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static RectTransform CreateFullStretch(string name, Transform parent)
        {
            RectTransform rt = CreateRect(name, parent);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return rt;
        }

        private static void AssignAudioMixerGroups(AudioSource musicSource, AudioSource sfxSource)
        {
            AudioMixer mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>(AudioMixerPath);
            if (mixer == null)
            {
                return;
            }

            AudioMixerGroup[] musicGroups = mixer.FindMatchingGroups("Music");
            if (musicGroups.Length > 0)
            {
                musicSource.outputAudioMixerGroup = musicGroups[0];
            }

            AudioMixerGroup[] sfxGroups = mixer.FindMatchingGroups("SFX");
            if (sfxGroups.Length > 0)
            {
                sfxSource.outputAudioMixerGroup = sfxGroups[0];
            }
        }

        private static void AssignConfigs(SerializedObject so, AudioSource musicSource, AudioSource sfxSource)
        {
            so.FindProperty("_saveConfig").objectReferenceValue = AssetDatabase.LoadAssetAtPath<SaveConfig>(ConfigFolder + "SaveConfig.asset");
            so.FindProperty("_currencyConfig").objectReferenceValue = AssetDatabase.LoadAssetAtPath<CurrencyConfig>(ConfigFolder + "CurrencyConfig.asset");
            so.FindProperty("_shopConfig").objectReferenceValue = AssetDatabase.LoadAssetAtPath<ShopConfig>(ConfigFolder + "ShopConfig.asset");
            so.FindProperty("_audioConfig").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioConfig>(ConfigFolder + "AudioConfig.asset");
            so.FindProperty("_localizationConfig").objectReferenceValue = AssetDatabase.LoadAssetAtPath<LocalizationConfig>(ConfigFolder + "LocalizationConfig.asset");
            so.FindProperty("_iapConfig").objectReferenceValue = AssetDatabase.LoadAssetAtPath<IapConfig>(ConfigFolder + "IapConfig.asset");
            so.FindProperty("_popupPriorityConfig").objectReferenceValue = AssetDatabase.LoadAssetAtPath<PopupPriorityConfig>(ConfigFolder + "PopupPriorityConfig.asset");
            so.FindProperty("_gameFeelPreset").objectReferenceValue = AssetDatabase.LoadAssetAtPath<UIGameFeelPreset>(ConfigFolder + "UIGameFeelPreset.asset");
            so.FindProperty("_musicSource").objectReferenceValue = musicSource;
            so.FindProperty("_sfxSource").objectReferenceValue = sfxSource;
        }

        private static void AssignUiRefs(SerializedObject so, SceneUiRefs refs, Sprite pillSprite)
        {
            so.FindProperty("_levelText").objectReferenceValue = refs.LevelText;
            so.FindProperty("_coinText").objectReferenceValue = refs.CoinText;
            so.FindProperty("_gemText").objectReferenceValue = refs.GemText;
            so.FindProperty("_coinPill").objectReferenceValue = refs.CoinPill;
            so.FindProperty("_gemPill").objectReferenceValue = refs.GemPill;
            so.FindProperty("_addCoinButton").objectReferenceValue = refs.AddCoinButton;
            so.FindProperty("_addGemButton").objectReferenceValue = refs.AddGemButton;

            AssignObjectArray(so.FindProperty("_tabPanels"), refs.TabPanels);
            AssignObjectArray(so.FindProperty("_tabCanvasGroups"), refs.TabCanvasGroups);
            AssignObjectArray(so.FindProperty("_tabButtons"), refs.TabButtons);
            AssignObjectArray(so.FindProperty("_tabButtonLabels"), refs.TabButtonLabels);
            so.FindProperty("_tabIndicator").objectReferenceValue = refs.TabIndicator;

            so.FindProperty("_heroTitleText").objectReferenceValue = refs.HeroTitleText;
            so.FindProperty("_heroLevelBadgeText").objectReferenceValue = refs.HeroLevelBadgeText;
            so.FindProperty("_progressPercentText").objectReferenceValue = refs.ProgressPercentText;
            so.FindProperty("_progressFillImage").objectReferenceValue = refs.ProgressFillImage;
            so.FindProperty("_progressBoostButton").objectReferenceValue = refs.ProgressBoostButton;
            so.FindProperty("_playButton").objectReferenceValue = refs.PlayButton;
            so.FindProperty("_playButtonLabel").objectReferenceValue = refs.PlayButtonLabel;
            so.FindProperty("_playButtonRect").objectReferenceValue = refs.PlayButtonRect;
            so.FindProperty("_dailyRewardCardButton").objectReferenceValue = refs.DailyRewardCardButton;
            so.FindProperty("_dailyRewardCardLabel").objectReferenceValue = refs.DailyRewardCardLabel;
            so.FindProperty("_specialDealCardButton").objectReferenceValue = refs.SpecialDealCardButton;
            so.FindProperty("_popupQueueCardButton").objectReferenceValue = refs.PopupQueueCardButton;
            so.FindProperty("_errorShakeCardButton").objectReferenceValue = refs.ErrorShakeCardButton;
            so.FindProperty("_errorShakeCardRect").objectReferenceValue = refs.ErrorShakeCardRect;

            so.FindProperty("_shopHeaderText").objectReferenceValue = refs.ShopHeaderText;
            so.FindProperty("_exchangeGemToCoinButton").objectReferenceValue = refs.ExchangeGemToCoinButton;
            so.FindProperty("_exchangeCardRect").objectReferenceValue = refs.ExchangeCardRect;
            so.FindProperty("_buyGemsButton").objectReferenceValue = refs.BuyGemsButton;
            so.FindProperty("_buyGemsCardRect").objectReferenceValue = refs.BuyGemsCardRect;
            so.FindProperty("_removeAdsButton").objectReferenceValue = refs.RemoveAdsButton;
            so.FindProperty("_removeAdsTitleText").objectReferenceValue = refs.RemoveAdsTitleText;
            so.FindProperty("_removeAdsPriceText").objectReferenceValue = refs.RemoveAdsPriceText;
            so.FindProperty("_restorePurchasesButton").objectReferenceValue = refs.RestorePurchasesButton;
            so.FindProperty("_restorePurchasesLabel").objectReferenceValue = refs.RestorePurchasesLabel;

            so.FindProperty("_settingsHeaderText").objectReferenceValue = refs.SettingsHeaderText;
            so.FindProperty("_musicLabel").objectReferenceValue = refs.MusicLabel;
            so.FindProperty("_musicToggle").objectReferenceValue = refs.MusicToggle;
            so.FindProperty("_musicSlider").objectReferenceValue = refs.MusicSlider;
            so.FindProperty("_sfxLabel").objectReferenceValue = refs.SfxLabel;
            so.FindProperty("_sfxToggle").objectReferenceValue = refs.SfxToggle;
            so.FindProperty("_sfxSlider").objectReferenceValue = refs.SfxSlider;
            so.FindProperty("_hapticsLabel").objectReferenceValue = refs.HapticsLabel;
            so.FindProperty("_hapticsToggle").objectReferenceValue = refs.HapticsToggle;
            so.FindProperty("_languageLabel").objectReferenceValue = refs.LanguageLabel;
            so.FindProperty("_languageValueText").objectReferenceValue = refs.LanguageValueText;
            so.FindProperty("_languageButton").objectReferenceValue = refs.LanguageButton;
            so.FindProperty("_privacyButton").objectReferenceValue = refs.PrivacyButton;
            so.FindProperty("_privacyButtonLabel").objectReferenceValue = refs.PrivacyButtonLabel;

            so.FindProperty("_toastCanvasGroup").objectReferenceValue = refs.ToastCanvasGroup;
            so.FindProperty("_toastRect").objectReferenceValue = refs.ToastRect;
            so.FindProperty("_toastText").objectReferenceValue = refs.ToastText;

            so.FindProperty("_popupOverlayRoot").objectReferenceValue = refs.PopupOverlayRoot;
            so.FindProperty("_popupBackdropCanvasGroup").objectReferenceValue = refs.PopupBackdropCanvasGroup;
            so.FindProperty("_popupCardRect").objectReferenceValue = refs.PopupCardRect;
            so.FindProperty("_popupHeaderRibbon").objectReferenceValue = refs.PopupHeaderRibbon;
            so.FindProperty("_popupTitleText").objectReferenceValue = refs.PopupTitleText;
            so.FindProperty("_popupBodyText").objectReferenceValue = refs.PopupBodyText;
            so.FindProperty("_popupPrimaryButton").objectReferenceValue = refs.PopupPrimaryButton;
            so.FindProperty("_popupPrimaryLabel").objectReferenceValue = refs.PopupPrimaryLabel;
            so.FindProperty("_popupCloseButton").objectReferenceValue = refs.PopupCloseButton;

            so.FindProperty("_roundedPillSprite").objectReferenceValue = pillSprite;
        }

        private static void AssignObjectArray<T>(SerializedProperty property, T[] values) where T : Object
        {
            property.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }
        }

        private static Sprite EnsureRoundedSprite(string assetPath, int size, float radius, float border)
        {
            EnsureDirectoryForAssetPath(assetPath);

            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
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

            byte[] png = tex.EncodeToPNG();
            Object.DestroyImmediate(tex);
            File.WriteAllBytes(ToFullPath(assetPath), png);

            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(assetPath);
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spriteBorder = new Vector4(border, border, border, border);
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.filterMode = FilterMode.Bilinear;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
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

        private sealed class SceneUiRefs
        {
            public TMP_Text LevelText;
            public TMP_Text CoinText;
            public TMP_Text GemText;
            public RectTransform CoinPill;
            public RectTransform GemPill;
            public UnityEngine.UI.Button AddCoinButton;
            public UnityEngine.UI.Button AddGemButton;

            public readonly GameObject[] TabPanels = new GameObject[3];
            public readonly CanvasGroup[] TabCanvasGroups = new CanvasGroup[3];
            public readonly UnityEngine.UI.Button[] TabButtons = new UnityEngine.UI.Button[3];
            public readonly TMP_Text[] TabButtonLabels = new TMP_Text[3];
            public RectTransform TabIndicator;

            public TMP_Text HeroTitleText;
            public TMP_Text HeroLevelBadgeText;
            public TMP_Text ProgressPercentText;
            public UnityEngine.UI.Image ProgressFillImage;
            public UnityEngine.UI.Button ProgressBoostButton;
            public UnityEngine.UI.Button PlayButton;
            public TMP_Text PlayButtonLabel;
            public RectTransform PlayButtonRect;
            public UnityEngine.UI.Button DailyRewardCardButton;
            public TMP_Text DailyRewardCardLabel;
            public UnityEngine.UI.Button SpecialDealCardButton;
            public UnityEngine.UI.Button PopupQueueCardButton;
            public UnityEngine.UI.Button ErrorShakeCardButton;
            public RectTransform ErrorShakeCardRect;

            public TMP_Text ShopHeaderText;
            public UnityEngine.UI.Button ExchangeGemToCoinButton;
            public RectTransform ExchangeCardRect;
            public UnityEngine.UI.Button BuyGemsButton;
            public RectTransform BuyGemsCardRect;
            public UnityEngine.UI.Button RemoveAdsButton;
            public TMP_Text RemoveAdsTitleText;
            public TMP_Text RemoveAdsPriceText;
            public UnityEngine.UI.Button RestorePurchasesButton;
            public TMP_Text RestorePurchasesLabel;

            public TMP_Text SettingsHeaderText;
            public TMP_Text MusicLabel;
            public UnityEngine.UI.Toggle MusicToggle;
            public UnityEngine.UI.Slider MusicSlider;
            public TMP_Text SfxLabel;
            public UnityEngine.UI.Toggle SfxToggle;
            public UnityEngine.UI.Slider SfxSlider;
            public TMP_Text HapticsLabel;
            public UnityEngine.UI.Toggle HapticsToggle;
            public TMP_Text LanguageLabel;
            public TMP_Text LanguageValueText;
            public UnityEngine.UI.Button LanguageButton;
            public UnityEngine.UI.Button PrivacyButton;
            public TMP_Text PrivacyButtonLabel;

            public CanvasGroup ToastCanvasGroup;
            public RectTransform ToastRect;
            public TMP_Text ToastText;

            public GameObject PopupOverlayRoot;
            public CanvasGroup PopupBackdropCanvasGroup;
            public RectTransform PopupCardRect;
            public UnityEngine.UI.Image PopupHeaderRibbon;
            public TMP_Text PopupTitleText;
            public TMP_Text PopupBodyText;
            public UnityEngine.UI.Button PopupPrimaryButton;
            public TMP_Text PopupPrimaryLabel;
            public UnityEngine.UI.Button PopupCloseButton;
        }
    }
}
