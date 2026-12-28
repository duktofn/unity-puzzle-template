using System;
using System.Collections.Generic;
using NUnit.Framework;
using PuzzleKit.Core;
using PuzzleKit.UILayout.Editor;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityObject = UnityEngine.Object;

namespace PuzzleKit.UILayout.Tests.EditMode
{
    [TestFixture]
    public sealed class UILayoutBuilderEditModeTests
    {
        private const string TempOutputFolder = "Assets/_TempUILayoutBuilderTest";
        private const string TempPreviewOutputFolder = "Assets/_TempUILayoutPreviewTest";

        private UILayoutBuilder.BuildResult _buildResult;
        private GameObject _loadingPrefab;
        private GameObject _mainMenuPrefab;
        private GameObject _gameplayHudPrefab;

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            if (AssetDatabase.IsValidFolder(TempOutputFolder))
            {
                AssetDatabase.DeleteAsset(TempOutputFolder);
            }

            _buildResult = UILayoutBuilder.BuildIntoFolder(TempOutputFolder, createPreviewScene: false);
            _loadingPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(_buildResult.LoadingScreenPrefabPath);
            _mainMenuPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(_buildResult.MainMenuPrefabPath);
            _gameplayHudPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(_buildResult.GameplayHudPrefabPath);
        }

        [OneTimeTearDown]
        public void OneTimeTearDown()
        {
            _loadingPrefab = null;
            _mainMenuPrefab = null;
            _gameplayHudPrefab = null;

            if (AssetDatabase.IsValidFolder(TempOutputFolder))
            {
                AssetDatabase.DeleteAsset(TempOutputFolder);
            }

            if (AssetDatabase.IsValidFolder(TempPreviewOutputFolder))
            {
                AssetDatabase.DeleteAsset(TempPreviewOutputFolder);
            }

            AssetDatabase.Refresh();
        }

        [Test]
        public void BuildIntoFolder_CreatesAllPrefabsWithWiredViewsAndRejectsInvalidFolders()
        {
            Assert.That(_loadingPrefab, Is.Not.Null);
            Assert.That(_mainMenuPrefab, Is.Not.Null);
            Assert.That(_gameplayHudPrefab, Is.Not.Null);

            Assert.That(AssetDatabase.LoadAssetAtPath<Sprite>(_buildResult.RoundedRectSpritePath), Is.Not.Null);
            Assert.That(AssetDatabase.LoadAssetAtPath<Sprite>(_buildResult.RoundedPillSpritePath), Is.Not.Null);
            Assert.That(AssetDatabase.LoadAssetAtPath<Sprite>(_buildResult.CircleSpritePath), Is.Not.Null);

            AssertCanvasSetup(_loadingPrefab);
            AssertCanvasSetup(_mainMenuPrefab);
            AssertCanvasSetup(_gameplayHudPrefab);

            LoadingScreenView loadingView = _loadingPrefab.GetComponentInChildren<LoadingScreenView>(includeInactive: true);
            Assert.That(loadingView, Is.Not.Null);
            AssertObjectRefsNotNull(loadingView, "_progressFillImage", "_percentText");
            Image fillImage = GetObjectRef<Image>(loadingView, "_progressFillImage");
            Assert.That(fillImage.type, Is.EqualTo(Image.Type.Filled));

            TopHudBarView topHud = _mainMenuPrefab.GetComponentInChildren<TopHudBarView>(includeInactive: true);
            MainMenuNavigationView nav = _mainMenuPrefab.GetComponentInChildren<MainMenuNavigationView>(includeInactive: true);
            HomeScreenView home = _mainMenuPrefab.GetComponentInChildren<HomeScreenView>(includeInactive: true);
            HomePopupCoordinator coordinator = _mainMenuPrefab.GetComponentInChildren<HomePopupCoordinator>(includeInactive: true);
            SettingsTabView settings = _mainMenuPrefab.GetComponentInChildren<SettingsTabView>(includeInactive: true);
            DailyWeeklyLoginPopupView login = _mainMenuPrefab.GetComponentInChildren<DailyWeeklyLoginPopupView>(includeInactive: true);

            Assert.That(topHud, Is.Not.Null);
            Assert.That(nav, Is.Not.Null);
            Assert.That(home, Is.Not.Null);
            Assert.That(coordinator, Is.Not.Null);
            Assert.That(settings, Is.Not.Null);
            Assert.That(login, Is.Not.Null);

            AssertObjectRefsNotNull(topHud, "_profileButton", "_coinPillRect", "_coinText", "_addCoinButton", "_secondaryPillRect", "_secondaryText", "_addSecondaryButton");
            Assert.That(nav.TabCount, Is.EqualTo(3));
            AssertObjectRefsNotNull(home, "_leftRailScrollRect", "_rightRailScrollRect", "_playButton", "_playButtonRect", "_playLevelText");
            AssertObjectRefsNotNull(coordinator, "_homeScreenView", "_navigationView");
            AssertObjectRefsNotNull(settings, "_soundToggleButton", "_soundToggleIcon", "_soundSlider", "_musicToggleButton", "_musicToggleIcon", "_musicSlider", "_hapticsToggleButton", "_hapticsToggleIcon", "_toggleOnSprite", "_toggleOffSprite", "_languageDropdown", "_privacyButton");
            AssertObjectRefsNotNull(login, "_popupRoot", "_backdropCanvasGroup", "_cardRect", "_closeButton", "_backdropCloseButton", "_dailySectionRoot", "_dailyRewardIcon", "_dailyAmountText", "_dailyClaimButton", "_dailyClaimedMark", "_weeklySectionRoot", "_weeklyClaimButton", "_streakRecoveryButton", "_coinSprite", "_gemSprite", "_coinFlyFx", "_gemFlyFx", "_coinFlyTarget", "_gemFlyTarget");

            GameplayHudView gameplayHud = _gameplayHudPrefab.GetComponentInChildren<GameplayHudView>(includeInactive: true);
            LevelDifficultyIntroView difficultyIntro = _gameplayHudPrefab.GetComponentInChildren<LevelDifficultyIntroView>(includeInactive: true);
            GameplayPausePopupView pausePopup = _gameplayHudPrefab.GetComponentInChildren<GameplayPausePopupView>(includeInactive: true);
            WinPopupView winPopup = _gameplayHudPrefab.GetComponentInChildren<WinPopupView>(includeInactive: true);
            LosePopupView losePopup = _gameplayHudPrefab.GetComponentInChildren<LosePopupView>(includeInactive: true);

            Assert.That(gameplayHud, Is.Not.Null);
            Assert.That(difficultyIntro, Is.Not.Null);
            Assert.That(pausePopup, Is.Not.Null);
            Assert.That(winPopup, Is.Not.Null);
            Assert.That(losePopup, Is.Not.Null);

            AssertObjectRefsNotNull(gameplayHud, "_pauseButton", "_levelText", "_movesPillRoot", "_movesText", "_speedToggleButton", "_speedToggleImage", "_speedNormalSprite", "_speedFastSprite");
            AssertObjectRefsNotNull(difficultyIntro, "_overlayRoot", "_backdropCanvasGroup", "_skipButton");
            AssertObjectRefsNotNull(pausePopup, "_popupRoot", "_backdropCanvasGroup", "_cardRect", "_closeButton", "_backdropCloseButton", "_soundToggleButton", "_soundToggleIcon", "_soundSlider", "_musicToggleButton", "_musicToggleIcon", "_musicSlider", "_hapticsToggleButton", "_hapticsToggleIcon", "_toggleOnSprite", "_toggleOffSprite", "_restartButton", "_homeButton");
            AssertObjectRefsNotNull(winPopup, "_popupRoot", "_backdropCanvasGroup", "_cardRect", "_vfxAnchor", "_rewardGroup", "_adRewardButton", "_adRewardAmountText", "_claimRewardButton", "_baseRewardAmountText", "_navigationGroup", "_nextLevelButton", "_homeButton");
            AssertObjectRefsNotNull(losePopup, "_popupRoot", "_backdropCanvasGroup", "_cardRect", "_reviveGroup", "_payContinueButton", "_payCostText", "_adContinueButton", "_giveUpButton", "_navigationGroup", "_retryButton", "_homeButton");

            Assert.Throws<ArgumentException>(() => UILayoutBuilder.BuildIntoFolder("", createPreviewScene: false));
            Assert.Throws<ArgumentException>(() => UILayoutBuilder.BuildIntoFolder("Packages/Outside", createPreviewScene: false));
            Assert.Throws<ArgumentException>(() => UILayoutBuilder.BuildIntoFolder("Assets/../Outside", createPreviewScene: false));
            Assert.Throws<ArgumentException>(() => UILayoutBuilder.BuildIntoFolder("Assets/.. /Outside", createPreviewScene: false));
        }

        [Test]
        public void BuildIntoFolder_WithPreviewScene_CreatesSceneWithoutDisturbingActiveScene()
        {
            const string secondPreviewFolder = "Assets/_TempUILayoutPreviewTestSecond";
            if (AssetDatabase.IsValidFolder(TempPreviewOutputFolder))
            {
                AssetDatabase.DeleteAsset(TempPreviewOutputFolder);
            }

            if (AssetDatabase.IsValidFolder(secondPreviewFolder))
            {
                AssetDatabase.DeleteAsset(secondPreviewFolder);
            }

            try
            {
                UILayoutBuilder.BuildResult previewResult = UILayoutBuilder.BuildIntoFolder(TempPreviewOutputFolder, createPreviewScene: true);
                Assert.That(previewResult.PreviewScenePath, Is.EqualTo(TempPreviewOutputFolder + "/UILayoutPreview.unity"));
                Assert.That(AssetDatabase.LoadAssetAtPath<SceneAsset>(previewResult.PreviewScenePath), Is.Not.Null);

                Scene savedActive = EditorSceneManager.OpenScene(previewResult.PreviewScenePath, OpenSceneMode.Single);
                int sceneCountBefore = SceneManager.sceneCount;

                UILayoutBuilder.BuildResult additiveResult = UILayoutBuilder.BuildIntoFolder(secondPreviewFolder, createPreviewScene: true);
                Assert.That(additiveResult.PreviewScenePath, Is.EqualTo(secondPreviewFolder + "/UILayoutPreview.unity"));
                Assert.That(AssetDatabase.LoadAssetAtPath<SceneAsset>(additiveResult.PreviewScenePath), Is.Not.Null);
                Assert.That(SceneManager.GetActiveScene(), Is.EqualTo(savedActive));
                Assert.That(SceneManager.sceneCount, Is.EqualTo(sceneCountBefore));

                UILayoutBuilder.BuildResult rebuildSameResult = UILayoutBuilder.BuildIntoFolder(TempPreviewOutputFolder, createPreviewScene: true);
                Assert.That(rebuildSameResult.PreviewScenePath, Is.EqualTo(TempPreviewOutputFolder + "/UILayoutPreview.unity"));
            }
            finally
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                if (AssetDatabase.IsValidFolder(TempPreviewOutputFolder))
                {
                    AssetDatabase.DeleteAsset(TempPreviewOutputFolder);
                }

                if (AssetDatabase.IsValidFolder(secondPreviewFolder))
                {
                    AssetDatabase.DeleteAsset(secondPreviewFolder);
                }

                AssetDatabase.Refresh();
            }
        }

        [Test]
        public void MainMenuLayout_HasThreeTabsAndSevenWeeklySlots()
        {
            MainMenuNavigationView nav = _mainMenuPrefab.GetComponentInChildren<MainMenuNavigationView>(includeInactive: true);
            SerializedObject navSo = new SerializedObject(nav);

            Assert.That(navSo.FindProperty("_defaultTabId").stringValue, Is.EqualTo(MainMenuNavigationView.HomeTabId));

            SerializedProperty tabsProp = navSo.FindProperty("_tabs");
            Assert.That(tabsProp, Is.Not.Null);
            Assert.That(tabsProp.arraySize, Is.EqualTo(3));

            SerializedProperty shopTab = tabsProp.GetArrayElementAtIndex(0);
            SerializedProperty homeTab = tabsProp.GetArrayElementAtIndex(1);
            SerializedProperty settingsTab = tabsProp.GetArrayElementAtIndex(2);

            RectTransform shopPanel = AssertTabEntryWired(shopTab, MainMenuNavigationView.ShopTabId, expectedActiveIndicator: false);
            RectTransform homePanel = AssertTabEntryWired(homeTab, MainMenuNavigationView.HomeTabId, expectedActiveIndicator: true);
            RectTransform settingsPanel = AssertTabEntryWired(settingsTab, MainMenuNavigationView.SettingsTabId, expectedActiveIndicator: false);

            Assert.That(shopPanel.childCount, Is.EqualTo(0), "ShopPanel must remain an empty placeholder container.");

            HomeScreenView home = homePanel.GetComponent<HomeScreenView>();
            Assert.That(home, Is.Not.Null);
            Assert.That(settingsPanel.GetComponent<SettingsTabView>(), Is.Not.Null);

            SerializedObject homeSo = new SerializedObject(home);
            SerializedProperty popupButtonsProp = homeSo.FindProperty("_popupButtons");
            Assert.That(popupButtonsProp, Is.Not.Null);
            Assert.That(popupButtonsProp.arraySize, Is.EqualTo(3));

            Button loginButton = AssertPopupButtonSlotWired(popupButtonsProp.GetArrayElementAtIndex(0), HomePopupIds.LoginRewards, expectBadge: true);
            Button starterPackButton = AssertPopupButtonSlotWired(popupButtonsProp.GetArrayElementAtIndex(1), HomePopupIds.StarterPack, expectBadge: false);
            Button noAdsButton = AssertPopupButtonSlotWired(popupButtonsProp.GetArrayElementAtIndex(2), HomePopupIds.NoAds, expectBadge: false);

            ScrollRect leftRail = GetObjectRef<ScrollRect>(home, "_leftRailScrollRect");
            ScrollRect rightRail = GetObjectRef<ScrollRect>(home, "_rightRailScrollRect");
            AssertSideRailWired(leftRail);
            AssertSideRailWired(rightRail);
            Assert.That(loginButton.transform.IsChildOf(leftRail.content), Is.True);
            Assert.That(starterPackButton.transform.IsChildOf(leftRail.content), Is.True);
            Assert.That(noAdsButton.transform.IsChildOf(rightRail.content), Is.True);

            SettingsTabView settings = settingsPanel.GetComponent<SettingsTabView>();
            TMP_Dropdown dropdown = GetObjectRef<TMP_Dropdown>(settings, "_languageDropdown");
            Assert.That(dropdown.template, Is.Not.Null);
            Assert.That(dropdown.template.gameObject.activeSelf, Is.False);
            Assert.That(dropdown.captionText, Is.Not.Null);
            Assert.That(dropdown.itemText, Is.Not.Null);
            Assert.That(dropdown.template.GetComponentInChildren<RectMask2D>(includeInactive: true), Is.Not.Null);

            Slider soundSlider = GetObjectRef<Slider>(settings, "_soundSlider");
            Image sliderBg = soundSlider.transform.Find("Background").GetComponent<Image>();
            Assert.That(sliderBg.raycastTarget, Is.True);

            TopHudBarView topHud = _mainMenuPrefab.GetComponentInChildren<TopHudBarView>(includeInactive: true);
            Assert.That(topHud.GetComponent<Canvas>(), Is.Not.Null);

            DailyWeeklyLoginPopupView login = _mainMenuPrefab.GetComponentInChildren<DailyWeeklyLoginPopupView>(includeInactive: true);
            Assert.That(login.gameObject.activeSelf, Is.False);
            Assert.That(login.GetComponent<Canvas>(), Is.Not.Null);
            Assert.That(login.PopupId, Is.EqualTo(HomePopupIds.LoginRewards));

            HomePopupCoordinator coordinator = _mainMenuPrefab.GetComponentInChildren<HomePopupCoordinator>(includeInactive: true);
            Assert.That(coordinator, Is.Not.Null);
            SerializedObject coordinatorSo = new SerializedObject(coordinator);
            Assert.That(coordinatorSo.FindProperty("_homeScreenView").objectReferenceValue, Is.EqualTo(home));
            Assert.That(coordinatorSo.FindProperty("_navigationView").objectReferenceValue, Is.EqualTo(nav));
            Assert.That(coordinatorSo.FindProperty("_homeTabId").stringValue, Is.EqualTo(MainMenuNavigationView.HomeTabId));
            SerializedProperty initialPopupsProp = coordinatorSo.FindProperty("_initialPopups");
            Assert.That(initialPopupsProp.arraySize, Is.EqualTo(1));
            Assert.That(initialPopupsProp.GetArrayElementAtIndex(0).objectReferenceValue, Is.EqualTo(login));

            GameObject loginPopupRoot = GetObjectRef<GameObject>(login, "_popupRoot");
            Component coinFlyFx = GetObjectRef<Component>(login, "_coinFlyFx");
            Component gemFlyFx = GetObjectRef<Component>(login, "_gemFlyFx");
            Assert.That(coinFlyFx.transform.IsChildOf(loginPopupRoot.transform), Is.False);
            Assert.That(gemFlyFx.transform.IsChildOf(loginPopupRoot.transform), Is.False);

            RectTransform loginCard = GetObjectRef<RectTransform>(login, "_cardRect");
            Button loginClose = GetObjectRef<Button>(login, "_closeButton");
            Assert.That(loginClose.transform.GetSiblingIndex(), Is.EqualTo(loginCard.childCount - 1));

            SerializedObject loginSo = new SerializedObject(login);
            Assert.That(loginSo.FindProperty("_popupId").stringValue, Is.EqualTo(HomePopupIds.LoginRewards));
            SerializedProperty slotsProp = loginSo.FindProperty("_weeklyDaySlots");
            Assert.That(slotsProp.arraySize, Is.EqualTo(7));
            for (int i = 0; i < 7; i++)
            {
                SerializedProperty elem = slotsProp.GetArrayElementAtIndex(i);
                RectTransform slotRoot = elem.FindPropertyRelative("Root").objectReferenceValue as RectTransform;
                GameObject highlight = elem.FindPropertyRelative("CurrentHighlight").objectReferenceValue as GameObject;
                Assert.That(slotRoot, Is.Not.Null, $"Weekly slot {i} Root");
                Assert.That(elem.FindPropertyRelative("RewardIconImage").objectReferenceValue, Is.Not.Null, $"Weekly slot {i} RewardIconImage");
                Assert.That(elem.FindPropertyRelative("AmountText").objectReferenceValue, Is.Not.Null, $"Weekly slot {i} AmountText");
                Assert.That(elem.FindPropertyRelative("ClaimedMark").objectReferenceValue, Is.Not.Null, $"Weekly slot {i} ClaimedMark");
                Assert.That(highlight, Is.Not.Null, $"Weekly slot {i} CurrentHighlight");
                Assert.That(slotRoot.GetComponent<Image>(), Is.Null);
                Transform cardBg = slotRoot.Find("CardBackground");
                Assert.That(cardBg, Is.Not.Null);
                Assert.That(highlight.transform.GetSiblingIndex(), Is.LessThan(cardBg.GetSiblingIndex()));
            }
        }

        [Test]
        public void MainMenuLayout_SideRailsStayWithinSafeBoundsWhenOverflowing()
        {
            GameObject instance = UnityObject.Instantiate(_mainMenuPrefab);
            try
            {
                RectTransform rootRect = ConfigureTestCanvas(instance);

                HomeScreenView home = instance.GetComponentInChildren<HomeScreenView>(includeInactive: true);
                TopHudBarView topHud = instance.GetComponentInChildren<TopHudBarView>(includeInactive: true);
                ScrollRect leftRail = GetObjectRef<ScrollRect>(home, "_leftRailScrollRect");
                ScrollRect rightRail = GetObjectRef<ScrollRect>(home, "_rightRailScrollRect");
                RectTransform playRect = GetObjectRef<RectTransform>(home, "_playButtonRect");
                RectTransform topHudRect = (RectTransform)topHud.transform;

                SerializedObject homeSo = new SerializedObject(home);
                RectTransform loginBadgeRect = homeSo.FindProperty("_popupButtons").GetArrayElementAtIndex(0).FindPropertyRelative("BadgeRoot").objectReferenceValue as RectTransform;
                Assert.That(loginBadgeRect, Is.Not.Null);
                loginBadgeRect.gameObject.SetActive(true);
                loginBadgeRect.localScale = Vector3.one * 1.15f;

                CloneRailChildren(leftRail.content, count: 8);
                CloneRailChildren(rightRail.content, count: 9);

                Canvas.ForceUpdateCanvases();
                LayoutRebuilder.ForceRebuildLayoutImmediate(rootRect);
                LayoutRebuilder.ForceRebuildLayoutImmediate(leftRail.content);
                LayoutRebuilder.ForceRebuildLayoutImmediate(rightRail.content);
                home.RefreshRailScrolling();
                leftRail.verticalNormalizedPosition = 1f;
                Canvas.ForceUpdateCanvases();

                Rect leftViewportRect = GetWorldRect(leftRail.viewport);
                Rect rightViewportRect = GetWorldRect(rightRail.viewport);
                Rect playWorldRect = GetWorldRect(playRect);
                Rect topHudWorldRect = GetWorldRect(topHudRect);
                Rect badgeWorldRect = GetWorldRect(loginBadgeRect);

                Assert.That(leftViewportRect.height, Is.GreaterThan(0f));
                Assert.That(rightViewportRect.height, Is.GreaterThan(0f));
                Assert.That(leftRail.content.rect.height, Is.GreaterThan(leftRail.viewport.rect.height));
                Assert.That(leftRail.vertical, Is.True);
                Assert.That(rightRail.content.rect.height, Is.GreaterThan(rightRail.viewport.rect.height));
                Assert.That(rightRail.vertical, Is.True);
                Assert.That(leftViewportRect.Overlaps(playWorldRect), Is.False, "LeftSideRail viewport must not overlap PlayLevelButton.");
                Assert.That(rightViewportRect.Overlaps(playWorldRect), Is.False, "RightSideRail viewport must not overlap PlayLevelButton.");
                Assert.That(leftViewportRect.Overlaps(topHudWorldRect), Is.False, "LeftSideRail viewport must not overlap TopHudCanvas.");
                Assert.That(rightViewportRect.Overlaps(topHudWorldRect), Is.False, "RightSideRail viewport must not overlap TopHudCanvas.");
                Assert.That(badgeWorldRect.xMin, Is.GreaterThanOrEqualTo(leftViewportRect.xMin), "Pulsing LoginBadge must not clip on left edge.");
                Assert.That(badgeWorldRect.xMax, Is.LessThanOrEqualTo(leftViewportRect.xMax), "Pulsing LoginBadge must not clip on right edge.");
                Assert.That(badgeWorldRect.yMin, Is.GreaterThanOrEqualTo(leftViewportRect.yMin), "Pulsing LoginBadge must not clip on bottom edge.");
                Assert.That(badgeWorldRect.yMax, Is.LessThanOrEqualTo(leftViewportRect.yMax), "Pulsing LoginBadge must not clip on top edge.");
            }
            finally
            {
                UnityObject.DestroyImmediate(instance);
            }
        }

        [Test]
        public void GameplayHudLayout_HasBoostersDifficultyTiersPopupsAndClearBoardCenter()
        {
            GameplayHudView hud = _gameplayHudPrefab.GetComponentInChildren<GameplayHudView>(includeInactive: true);
            Assert.That(hud.BoosterSlots.Count, Is.EqualTo(3));

            string[] expectedIds = { "booster_1", "booster_2", "booster_3" };
            for (int i = 0; i < 3; i++)
            {
                BoosterOptionSlotView slot = hud.BoosterSlots[i];
                Assert.That(slot, Is.Not.Null);
                Assert.That(slot.BoosterId, Is.EqualTo(expectedIds[i]));
                AssertObjectRefsNotNull(slot, "_button", "_countBadgeRoot", "_countText", "_addBadgeRoot", "_lockedOverlay");
            }

            GameObject movesPill = GetObjectRef<GameObject>(hud, "_movesPillRoot");
            Assert.That(movesPill.activeSelf, Is.False);

            LevelDifficultyIntroView intro = _gameplayHudPrefab.GetComponentInChildren<LevelDifficultyIntroView>(includeInactive: true);
            GameplayPausePopupView pause = _gameplayHudPrefab.GetComponentInChildren<GameplayPausePopupView>(includeInactive: true);
            WinPopupView win = _gameplayHudPrefab.GetComponentInChildren<WinPopupView>(includeInactive: true);
            LosePopupView lose = _gameplayHudPrefab.GetComponentInChildren<LosePopupView>(includeInactive: true);

            Assert.That(intro.gameObject.activeSelf, Is.False);
            Assert.That(pause.gameObject.activeSelf, Is.False);
            Assert.That(win.gameObject.activeSelf, Is.False);
            Assert.That(lose.gameObject.activeSelf, Is.False);

            RectTransform pauseCard = GetObjectRef<RectTransform>(pause, "_cardRect");
            Button pauseClose = GetObjectRef<Button>(pause, "_closeButton");
            Assert.That(pauseClose.transform.GetSiblingIndex(), Is.EqualTo(pauseCard.childCount - 1));

            CanvasGroup winBackdrop = GetObjectRef<CanvasGroup>(win, "_backdropCanvasGroup");
            CanvasGroup loseBackdrop = GetObjectRef<CanvasGroup>(lose, "_backdropCanvasGroup");
            Assert.That(winBackdrop.GetComponent<Button>(), Is.Null);
            Assert.That(loseBackdrop.GetComponent<Button>(), Is.Null);
            Assert.That(winBackdrop.GetComponent<Image>().raycastTarget, Is.True);
            Assert.That(loseBackdrop.GetComponent<Image>().raycastTarget, Is.True);

            SerializedObject introSo = new SerializedObject(intro);
            AssertTierVisualWired(introSo, "_easyVisual", requireRibbon: false);
            AssertTierVisualWired(introSo, "_hardVisual", requireRibbon: true);
            AssertTierVisualWired(introSo, "_superHardVisual", requireRibbon: true);

            GameObject instance = UnityObject.Instantiate(_gameplayHudPrefab);
            try
            {
                ConfigureTestCanvas(instance);
                Canvas.ForceUpdateCanvases();

                Rect boardCenterArea = new Rect(-540f, -800f, 1080f, 1600f);
                Vector3[] corners = new Vector3[4];
                Graphic[] graphics = instance.GetComponentsInChildren<Graphic>(includeInactive: false);
                List<string> blockingNames = new List<string>();
                for (int i = 0; i < graphics.Length; i++)
                {
                    Graphic graphic = graphics[i];
                    if (!graphic.raycastTarget)
                    {
                        continue;
                    }

                    graphic.rectTransform.GetWorldCorners(corners);
                    Rect graphicRect = Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
                    if (graphicRect.Overlaps(boardCenterArea))
                    {
                        blockingNames.Add(graphic.gameObject.name);
                    }
                }

                Assert.That(blockingNames, Is.Empty, "Center board area must not be covered by any active raycastTarget Graphic.");
            }
            finally
            {
                UnityObject.DestroyImmediate(instance);
            }
        }

        [Test]
        public void AllPrefabs_ContainZeroStaticTmpTexts()
        {
            AssertOnlyAllowedTmpTexts(_loadingPrefab, CollectAllowedLoadingTmpTexts(_loadingPrefab));
            AssertOnlyAllowedTmpTexts(_mainMenuPrefab, CollectAllowedMainMenuTmpTexts(_mainMenuPrefab));
            AssertOnlyAllowedTmpTexts(_gameplayHudPrefab, CollectAllowedGameplayHudTmpTexts(_gameplayHudPrefab));
        }

        private static HashSet<TMP_Text> CollectAllowedLoadingTmpTexts(GameObject prefab)
        {
            var allowed = new HashSet<TMP_Text>();
            LoadingScreenView loading = prefab.GetComponentInChildren<LoadingScreenView>(includeInactive: true);
            AddRequiredTmp(allowed, GetObjectRef<TMP_Text>(loading, "_percentText"), "LoadingScreenView._percentText");
            return allowed;
        }

        private static HashSet<TMP_Text> CollectAllowedMainMenuTmpTexts(GameObject prefab)
        {
            var allowed = new HashSet<TMP_Text>();

            TopHudBarView topHud = prefab.GetComponentInChildren<TopHudBarView>(includeInactive: true);
            AddRequiredTmp(allowed, GetObjectRef<TMP_Text>(topHud, "_coinText"), "TopHudBarView._coinText");
            AddRequiredTmp(allowed, GetObjectRef<TMP_Text>(topHud, "_secondaryText"), "TopHudBarView._secondaryText");

            HomeScreenView home = prefab.GetComponentInChildren<HomeScreenView>(includeInactive: true);
            AddRequiredTmp(allowed, GetObjectRef<TMP_Text>(home, "_playLevelText"), "HomeScreenView._playLevelText");

            SettingsTabView settings = prefab.GetComponentInChildren<SettingsTabView>(includeInactive: true);
            TMP_Dropdown dropdown = GetObjectRef<TMP_Dropdown>(settings, "_languageDropdown");
            AddRequiredTmp(allowed, dropdown.captionText, "SettingsTabView._languageDropdown.captionText");
            AddRequiredTmp(allowed, dropdown.itemText, "SettingsTabView._languageDropdown.itemText");

            DailyWeeklyLoginPopupView login = prefab.GetComponentInChildren<DailyWeeklyLoginPopupView>(includeInactive: true);
            AddRequiredTmp(allowed, GetObjectRef<TMP_Text>(login, "_dailyAmountText"), "DailyWeeklyLoginPopupView._dailyAmountText");

            SerializedObject loginSo = new SerializedObject(login);
            SerializedProperty slotsProp = loginSo.FindProperty("_weeklyDaySlots");
            for (int i = 0; i < slotsProp.arraySize; i++)
            {
                TMP_Text amountText = slotsProp.GetArrayElementAtIndex(i).FindPropertyRelative("AmountText").objectReferenceValue as TMP_Text;
                AddRequiredTmp(allowed, amountText, $"WeeklyDaySlotView[{i}].AmountText");
            }

            return allowed;
        }

        private static HashSet<TMP_Text> CollectAllowedGameplayHudTmpTexts(GameObject prefab)
        {
            var allowed = new HashSet<TMP_Text>();

            GameplayHudView hud = prefab.GetComponentInChildren<GameplayHudView>(includeInactive: true);
            AddRequiredTmp(allowed, GetObjectRef<TMP_Text>(hud, "_levelText"), "GameplayHudView._levelText");
            AddRequiredTmp(allowed, GetObjectRef<TMP_Text>(hud, "_movesText"), "GameplayHudView._movesText");

            for (int i = 0; i < hud.BoosterSlots.Count; i++)
            {
                AddRequiredTmp(allowed, GetObjectRef<TMP_Text>(hud.BoosterSlots[i], "_countText"), $"BoosterOptionSlotView[{i}]._countText");
            }

            WinPopupView win = prefab.GetComponentInChildren<WinPopupView>(includeInactive: true);
            AddRequiredTmp(allowed, GetObjectRef<TMP_Text>(win, "_adRewardAmountText"), "WinPopupView._adRewardAmountText");
            AddRequiredTmp(allowed, GetObjectRef<TMP_Text>(win, "_baseRewardAmountText"), "WinPopupView._baseRewardAmountText");

            LosePopupView lose = prefab.GetComponentInChildren<LosePopupView>(includeInactive: true);
            AddRequiredTmp(allowed, GetObjectRef<TMP_Text>(lose, "_payCostText"), "LosePopupView._payCostText");

            return allowed;
        }

        private static void AssertOnlyAllowedTmpTexts(GameObject prefab, HashSet<TMP_Text> allowed)
        {
            TMP_Text[] allTexts = prefab.GetComponentsInChildren<TMP_Text>(includeInactive: true);
            List<string> disallowed = new List<string>();
            for (int i = 0; i < allTexts.Length; i++)
            {
                if (!allowed.Contains(allTexts[i]))
                {
                    disallowed.Add(GetHierarchyPath(allTexts[i].transform, prefab.transform));
                }
            }

            Assert.That(disallowed, Is.Empty, $"Found disallowed static TMP_Text components in '{prefab.name}': {string.Join(", ", disallowed)}");
            Assert.That(allTexts.Length, Is.EqualTo(allowed.Count), $"Unexpected TMP_Text count in '{prefab.name}'.");
        }

        private static void AddRequiredTmp(HashSet<TMP_Text> set, TMP_Text text, string label)
        {
            Assert.That(text, Is.Not.Null, $"Expected dynamic TMP_Text '{label}' to be wired.");
            set.Add(text);
        }

        private static void AssertCanvasSetup(GameObject prefab)
        {
            CanvasScaler scaler = prefab.GetComponent<CanvasScaler>();
            Assert.That(scaler, Is.Not.Null);
            Assert.That(scaler.uiScaleMode, Is.EqualTo(CanvasScaler.ScaleMode.ScaleWithScreenSize));
            Assert.That(scaler.referenceResolution, Is.EqualTo(new Vector2(1080f, 2340f)));
            Assert.That(scaler.screenMatchMode, Is.EqualTo(CanvasScaler.ScreenMatchMode.Expand));
            Assert.That(prefab.GetComponentInChildren<SafeAreaFitter>(includeInactive: true), Is.Not.Null);
            ResponsiveWidthFitter widthFitter = prefab.GetComponentInChildren<ResponsiveWidthFitter>(includeInactive: true);
            Assert.That(widthFitter, Is.Not.Null);
            Assert.That(widthFitter.MaxWidth, Is.EqualTo(1120f));
        }

        private static RectTransform AssertTabEntryWired(SerializedProperty prop, string expectedId, bool expectedActiveIndicator)
        {
            Assert.That(prop, Is.Not.Null, expectedId);
            Assert.That(prop.FindPropertyRelative("Id").stringValue, Is.EqualTo(expectedId));
            Assert.That(prop.FindPropertyRelative("Button").objectReferenceValue, Is.Not.Null, expectedId + ".Button");
            Assert.That(prop.FindPropertyRelative("Root").objectReferenceValue, Is.Not.Null, expectedId + ".Root");
            Assert.That(prop.FindPropertyRelative("IconRect").objectReferenceValue, Is.Not.Null, expectedId + ".IconRect");
            GameObject indicator = prop.FindPropertyRelative("ActiveIndicator").objectReferenceValue as GameObject;
            Assert.That(indicator, Is.Not.Null, expectedId + ".ActiveIndicator");
            Assert.That(indicator.activeSelf, Is.EqualTo(expectedActiveIndicator), expectedId + ".ActiveIndicator.activeSelf");
            RectTransform panelRoot = prop.FindPropertyRelative("PanelRoot").objectReferenceValue as RectTransform;
            Assert.That(panelRoot, Is.Not.Null, expectedId + ".PanelRoot");
            Assert.That(prop.FindPropertyRelative("VisibleByDefault").boolValue, Is.True, expectedId + ".VisibleByDefault");
            return panelRoot;
        }

        private static Button AssertPopupButtonSlotWired(SerializedProperty prop, string expectedPopupId, bool expectBadge)
        {
            Assert.That(prop, Is.Not.Null, expectedPopupId);
            Assert.That(prop.FindPropertyRelative("PopupId").stringValue, Is.EqualTo(expectedPopupId));
            Button button = prop.FindPropertyRelative("Button").objectReferenceValue as Button;
            Assert.That(button, Is.Not.Null, expectedPopupId + ".Button");
            UnityObject badgeRef = prop.FindPropertyRelative("BadgeRoot").objectReferenceValue;
            Assert.That(badgeRef, expectBadge ? Is.Not.Null : Is.Null, expectedPopupId + ".BadgeRoot");
            Assert.That(prop.FindPropertyRelative("VisibleByDefault").boolValue, Is.True, expectedPopupId + ".VisibleByDefault");
            return button;
        }

        private static void AssertSideRailWired(ScrollRect scrollRect)
        {
            Assert.That(scrollRect, Is.Not.Null);
            Assert.That(scrollRect.horizontal, Is.False);
            Assert.That(scrollRect.vertical, Is.False);
            Assert.That(scrollRect.movementType, Is.EqualTo(ScrollRect.MovementType.Clamped));
            Assert.That(scrollRect.scrollSensitivity, Is.EqualTo(25f));
            Assert.That(scrollRect.viewport, Is.Not.Null);
            Assert.That(scrollRect.viewport.GetComponent<RectMask2D>(), Is.Not.Null);
            Graphic viewportGraphic = scrollRect.viewport.GetComponent<Graphic>();
            Assert.That(viewportGraphic, Is.Not.Null);
            Assert.That(viewportGraphic.raycastTarget, Is.True);
            Assert.That(viewportGraphic.canvasRenderer.cullTransparentMesh, Is.True);
            Assert.That(scrollRect.content, Is.Not.Null);
            VerticalLayoutGroup layout = scrollRect.content.GetComponent<VerticalLayoutGroup>();
            Assert.That(layout, Is.Not.Null);
            Assert.That(layout.padding.top, Is.EqualTo(14));
            Assert.That(layout.padding.bottom, Is.EqualTo(14));
            Assert.That(layout.spacing, Is.EqualTo(24f));
            Assert.That(layout.childAlignment, Is.EqualTo(TextAnchor.UpperCenter));
            Assert.That(layout.childControlWidth, Is.False);
            Assert.That(layout.childControlHeight, Is.False);
            Assert.That(layout.childForceExpandWidth, Is.False);
            Assert.That(layout.childForceExpandHeight, Is.False);
            ContentSizeFitter fitter = scrollRect.content.GetComponent<ContentSizeFitter>();
            Assert.That(fitter, Is.Not.Null);
            Assert.That(fitter.horizontalFit, Is.EqualTo(ContentSizeFitter.FitMode.Unconstrained));
            Assert.That(fitter.verticalFit, Is.EqualTo(ContentSizeFitter.FitMode.PreferredSize));
        }

        private static RectTransform ConfigureTestCanvas(GameObject instance)
        {
            Canvas canvas = instance.GetComponent<Canvas>();
            CanvasScaler scaler = instance.GetComponent<CanvasScaler>();
            scaler.enabled = false;
            canvas.renderMode = RenderMode.WorldSpace;
            RectTransform rootRect = (RectTransform)instance.transform;
            rootRect.position = Vector3.zero;
            rootRect.localScale = Vector3.one;
            rootRect.sizeDelta = new Vector2(1080f, 2340f);
            return rootRect;
        }

        private static void CloneRailChildren(RectTransform content, int count)
        {
            GameObject template = content.GetChild(0).gameObject;
            for (int i = 0; i < count; i++)
            {
                UnityObject.Instantiate(template, content, worldPositionStays: false);
            }
        }

        private static Rect GetWorldRect(RectTransform rectTransform)
        {
            Vector3[] corners = new Vector3[4];
            rectTransform.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        private static void AssertTierVisualWired(SerializedObject introSo, string fieldName, bool requireRibbon)
        {
            SerializedProperty prop = introSo.FindProperty(fieldName);
            Assert.That(prop, Is.Not.Null, fieldName);
            Assert.That(prop.FindPropertyRelative("Root").objectReferenceValue, Is.Not.Null, fieldName + ".Root");
            Assert.That(prop.FindPropertyRelative("CharacterRect").objectReferenceValue, Is.Not.Null, fieldName + ".CharacterRect");
            Assert.That(prop.FindPropertyRelative("TitleRect").objectReferenceValue, Is.Not.Null, fieldName + ".TitleRect");
            if (requireRibbon)
            {
                Assert.That(prop.FindPropertyRelative("RibbonRect").objectReferenceValue, Is.Not.Null, fieldName + ".RibbonRect");
            }
        }

        private static void AssertObjectRefsNotNull(UnityObject target, params string[] propertyNames)
        {
            SerializedObject so = new SerializedObject(target);
            for (int i = 0; i < propertyNames.Length; i++)
            {
                SerializedProperty prop = so.FindProperty(propertyNames[i]);
                Assert.That(prop, Is.Not.Null, $"Property '{propertyNames[i]}' missing on {target.GetType().Name}.");
                Assert.That(prop.objectReferenceValue, Is.Not.Null, $"Reference '{propertyNames[i]}' is null on {target.GetType().Name}.");
            }
        }

        private static T GetObjectRef<T>(UnityObject target, string propertyName) where T : UnityObject
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty prop = so.FindProperty(propertyName);
            Assert.That(prop, Is.Not.Null, $"Property '{propertyName}' missing on {target.GetType().Name}.");
            return prop.objectReferenceValue as T;
        }

        private static string GetHierarchyPath(Transform target, Transform root)
        {
            string path = target.name;
            Transform current = target.parent;
            while (current != null && current != root)
            {
                path = current.name + "/" + path;
                current = current.parent;
            }

            return path;
        }
    }
}
