using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using PrimeTween;
using PuzzleKit.Core;
using PuzzleKit.GameFeel;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace PuzzleKit.UILayout.Tests.PlayMode
{
    public sealed class UILayoutPlayModeTests
    {
        private readonly List<UnityEngine.Object> _createdObjects = new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            for (int i = _createdObjects.Count - 1; i >= 0; i--)
            {
                if (_createdObjects[i] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_createdObjects[i]);
                }
            }

            _createdObjects.Clear();
        }

        [UnityTest]
        public IEnumerator LoadingScreen_RepeatedSetProgress_UpdatesPercentAndSnapsOnDisable() => UniTask.ToCoroutine(async () =>
        {
            RectTransform canvas = CreateCanvas("LoadingCanvas");
            GameObject viewGo = CreateChildRect(canvas, "LoadingView");
            Image fillImage = CreateImage(viewGo.transform, "Fill");
            fillImage.type = Image.Type.Filled;
            TMP_Text percentText = CreateText(viewGo.transform, "Percent");
            UIGameFeelPreset preset = CreatePreset(progressFillDuration: 0.45f);

            LoadingScreenView view = viewGo.AddComponent<LoadingScreenView>();
            SetField(view, "_progressFillImage", fillImage);
            SetField(view, "_percentText", percentText);
            SetField(view, "_gameFeelPreset", preset);

            await UniTask.NextFrame();

            view.SetProgressImmediate(-0.5f);
            Assert.AreEqual(0f, fillImage.fillAmount, 0.0001f);
            Assert.AreEqual("0%", percentText.text);

            view.SetProgressImmediate(float.NaN);
            Assert.AreEqual(0f, fillImage.fillAmount, 0.0001f);
            Assert.AreEqual("0%", percentText.text);

            view.SetProgressImmediate(1.75f);
            Assert.AreEqual(1f, fillImage.fillAmount, 0.0001f);
            Assert.AreEqual("100%", percentText.text);

            view.SetProgressImmediate(0f);
            view.SetProgress(0.8f, animate: true);
            Tween initialTween = GetField<Tween>(view, "_progressTween");
            Assert.IsTrue(initialTween.isAlive);
            await UniTask.WaitUntil(() => fillImage.fillAmount > 0f).Timeout(TimeSpan.FromSeconds(1));

            float firstMidFill = fillImage.fillAmount;
            Assert.Greater(firstMidFill, 0f);
            Assert.Less(firstMidFill, 0.8f);

            for (int i = 0; i < 3; i++)
            {
                view.SetProgress(0.8f, animate: true);
                Assert.IsTrue(initialTween.Equals(GetField<Tween>(view, "_progressTween")));
                await UniTask.NextFrame();
            }

            Assert.Greater(fillImage.fillAmount, firstMidFill);

            await initialTween;
            Assert.AreEqual(0.8f, fillImage.fillAmount, 0.001f);
            Assert.AreEqual("80%", percentText.text);

            SetField(preset, "_progressFillDuration", 1.5f);
            view.SetProgress(1f, animate: true);
            await UniTask.NextFrame();
            Assert.Less(fillImage.fillAmount, 1f);

            view.Hide();
            Assert.IsFalse(viewGo.activeSelf);
            Assert.AreEqual(1f, fillImage.fillAmount, 0.0001f);
            Assert.AreEqual("100%", percentText.text);
        });

        [UnityTest]
        public IEnumerator TopHudBar_ObserveEconomy_RollsAndSnapsOnUnbind() => UniTask.ToCoroutine(async () =>
        {
            RectTransform canvas = CreateCanvas("TopHudCanvas");
            GameObject viewGo = CreateChildRect(canvas, "TopHudView");
            viewGo.SetActive(false);

            Button profileButton = CreateButton(viewGo.transform, "Profile");
            Button addCoinButton = CreateButton(viewGo.transform, "AddCoin");
            Button addSecondaryButton = CreateButton(viewGo.transform, "AddSecondary");
            TMP_Text coinText = CreateText(viewGo.transform, "CoinText");
            TMP_Text secondaryText = CreateText(viewGo.transform, "SecondaryText");
            UIGameFeelPreset preset = CreatePreset(counterRollDuration: 1.5f);

            TopHudBarView view = viewGo.AddComponent<TopHudBarView>();
            SetField(view, "_profileButton", profileButton);
            SetField(view, "_addCoinButton", addCoinButton);
            SetField(view, "_addSecondaryButton", addSecondaryButton);
            SetField(view, "_coinText", coinText);
            SetField(view, "_secondaryText", secondaryText);
            SetField(view, "_gameFeelPreset", preset);
            viewGo.SetActive(true);

            await UniTask.NextFrame();

            int profileClicks = 0;
            int addCoinClicks = 0;
            int addSecondaryClicks = 0;
            view.ProfileClicked += () => profileClicks++;
            view.AddCoinClicked += () => addCoinClicks++;
            view.AddSecondaryClicked += () => addSecondaryClicks++;

            profileButton.onClick.Invoke();
            addCoinButton.onClick.Invoke();
            addSecondaryButton.onClick.Invoke();
            Assert.AreEqual(1, profileClicks);
            Assert.AreEqual(1, addCoinClicks);
            Assert.AreEqual(1, addSecondaryClicks);

            using FakeEconomyService economy = new FakeEconomyService();
            economy.SetBalance("coin", 100, "init");
            economy.SetBalance("gem", 25, "init");

            view.Bind(economy, "coin", "gem");
            Assert.AreEqual("100", coinText.text);
            Assert.AreEqual("25", secondaryText.text);

            economy.SetBalance("coin", 500, "reward");
            object primaryCounter = GetField<object>(view, "_primaryCounter");
            await UniTask.WaitUntil(() => long.Parse(coinText.text, CultureInfo.InvariantCulture) > 100L)
                .Timeout(TimeSpan.FromSeconds(1));

            long midBefore = long.Parse(coinText.text, CultureInfo.InvariantCulture);
            Assert.Greater(midBefore, 100L);
            Assert.Less(midBefore, 500L);

            Tween rollBefore = GetField<Tween>(primaryCounter, "_rollTween");
            view.SetBalances(500, 25, animate: true);
            Tween rollAfter = GetField<Tween>(primaryCounter, "_rollTween");
            Assert.IsTrue(rollBefore.Equals(rollAfter));

            await UniTask.WaitUntil(() => long.Parse(coinText.text, CultureInfo.InvariantCulture) > midBefore)
                .Timeout(TimeSpan.FromSeconds(1));

            long midAfter = long.Parse(coinText.text, CultureInfo.InvariantCulture);
            Assert.Greater(midAfter, midBefore);

            economy.SetBalance("coin", 1000, "bonus");
            economy.SetBalance("gem", 200, "bonus");
            await UniTask.NextFrame();
            Assert.AreNotEqual("1000", coinText.text);

            view.Unbind();
            Assert.AreEqual("1000", coinText.text);
            Assert.AreEqual("200", secondaryText.text);

            economy.SetBalance("coin", 9999, "ignored");
            economy.SetBalance("gem", 888, "ignored");
            Assert.AreEqual("1000", coinText.text);
            Assert.AreEqual("200", secondaryText.text);
        });

        [UnityTest]
        public IEnumerator MainMenuNavigation_SelectTabsAndResizeWhileDisabled_AlignsPanels() => UniTask.ToCoroutine(async () =>
        {
            RectTransform canvas = CreateCanvas("NavCanvas");
            GameObject containerGo = CreateChildRect(canvas, "PanelContainer");
            RectTransform containerRect = containerGo.GetComponent<RectTransform>();
            containerRect.sizeDelta = new Vector2(1080f, 1920f);

            RectTransform shopPanel = CreateChildRect(containerRect, "ShopPanel").GetComponent<RectTransform>();
            RectTransform homePanel = CreateChildRect(containerRect, "HomePanel").GetComponent<RectTransform>();
            RectTransform settingsPanel = CreateChildRect(containerRect, "SettingsPanel").GetComponent<RectTransform>();

            GameObject viewGo = CreateChildRect(canvas, "NavView");
            viewGo.SetActive(false);

            MainMenuNavigationView.TabSlot shopSlot = CreateTabSlot(viewGo.transform, "ShopTab");
            MainMenuNavigationView.TabSlot homeSlot = CreateTabSlot(viewGo.transform, "HomeTab");
            MainMenuNavigationView.TabSlot settingsSlot = CreateTabSlot(viewGo.transform, "SettingsTab");

            MainMenuNavigationView view = viewGo.AddComponent<MainMenuNavigationView>();
            SetField(view, "_shopTab", shopSlot);
            SetField(view, "_homeTab", homeSlot);
            SetField(view, "_settingsTab", settingsSlot);
            SetField(view, "_shopPanelRoot", shopPanel);
            SetField(view, "_homePanelRoot", homePanel);
            SetField(view, "_settingsPanelRoot", settingsPanel);
            SetField(view, "_slideDuration", 0.05f);
            viewGo.SetActive(true);

            Assert.AreEqual(MainMenuTab.Home, view.ActiveTab);
            Assert.AreEqual(-1080f, shopPanel.anchoredPosition.x, 0.5f);
            Assert.AreEqual(0f, homePanel.anchoredPosition.x, 0.5f);
            Assert.AreEqual(1080f, settingsPanel.anchoredPosition.x, 0.5f);
            Assert.IsFalse(shopSlot.ActiveIndicator.activeSelf);
            Assert.IsTrue(homeSlot.ActiveIndicator.activeSelf);
            Assert.IsFalse(settingsSlot.ActiveIndicator.activeSelf);

            List<MainMenuTab> tabEvents = new List<MainMenuTab>();
            view.TabChanged += tab => tabEvents.Add(tab);

            shopSlot.Button.onClick.Invoke();
            Assert.AreEqual(MainMenuTab.Shop, view.ActiveTab);
            CollectionAssert.AreEqual(new[] { MainMenuTab.Shop }, tabEvents);

            await UniTask.WaitUntil(() =>
                Mathf.Abs(shopPanel.anchoredPosition.x) <= 0.5f &&
                Mathf.Abs(homePanel.anchoredPosition.x - 1080f) <= 0.5f &&
                Mathf.Abs(settingsPanel.anchoredPosition.x - 2160f) <= 0.5f)
                .Timeout(TimeSpan.FromSeconds(1));
            Assert.AreEqual(0f, shopPanel.anchoredPosition.x, 0.5f);
            Assert.AreEqual(1080f, homePanel.anchoredPosition.x, 0.5f);
            Assert.AreEqual(2160f, settingsPanel.anchoredPosition.x, 0.5f);
            Assert.IsTrue(shopSlot.ActiveIndicator.activeSelf);
            Assert.IsFalse(homeSlot.ActiveIndicator.activeSelf);

            view.SelectTab(MainMenuTab.Shop, animate: true);
            Assert.AreEqual(1, tabEvents.Count);

            view.SelectTab(MainMenuTab.Settings, animate: false);
            Assert.AreEqual(MainMenuTab.Settings, view.ActiveTab);
            CollectionAssert.AreEqual(new[] { MainMenuTab.Shop, MainMenuTab.Settings }, tabEvents);
            Assert.AreEqual(-2160f, shopPanel.anchoredPosition.x, 0.5f);
            Assert.AreEqual(-1080f, homePanel.anchoredPosition.x, 0.5f);
            Assert.AreEqual(0f, settingsPanel.anchoredPosition.x, 0.5f);

            viewGo.SetActive(false);
            containerRect.sizeDelta = new Vector2(1440f, 1920f);
            Assert.AreEqual(-2160f, shopPanel.anchoredPosition.x, 0.5f);

            viewGo.SetActive(true);
            Assert.AreEqual(-2880f, shopPanel.anchoredPosition.x, 0.5f);
            Assert.AreEqual(-1440f, homePanel.anchoredPosition.x, 0.5f);
            Assert.AreEqual(0f, settingsPanel.anchoredPosition.x, 0.5f);
        });

        [UnityTest]
        public IEnumerator HomeScreen_LevelAndLoginBadge_RespectsActiveHierarchy() => UniTask.ToCoroutine(async () =>
        {
            RectTransform canvas = CreateCanvas("HomeCanvas");
            GameObject parentGo = CreateChildRect(canvas, "HomeParent");
            GameObject viewGo = CreateChildRect(parentGo.transform, "HomeView");
            viewGo.SetActive(false);

            Button loginButton = CreateButton(viewGo.transform, "LoginBtn");
            RectTransform badgeRect = CreateChildRect(loginButton.transform, "LoginBadge").GetComponent<RectTransform>();
            badgeRect.gameObject.SetActive(false);
            Button starterPackButton = CreateButton(viewGo.transform, "StarterPackBtn");
            Button noAdsButton = CreateButton(viewGo.transform, "NoAdsBtn");
            Button playButton = CreateButton(viewGo.transform, "PlayBtn");
            TMP_Text playLevelText = CreateText(playButton.transform, "PlayLevelText");

            HomeScreenView view = viewGo.AddComponent<HomeScreenView>();
            SetField(view, "_loginPopupButton", loginButton);
            SetField(view, "_loginBadgeRoot", badgeRect);
            SetField(view, "_starterPackButton", starterPackButton);
            SetField(view, "_noAdsButton", noAdsButton);
            SetField(view, "_playButton", playButton);
            SetField(view, "_playButtonRect", playButton.GetComponent<RectTransform>());
            SetField(view, "_playLevelText", playLevelText);
            viewGo.SetActive(true);

            view.SetLevel(0);
            Assert.AreEqual("Level 1", playLevelText.text);

            view.SetLevel(7);
            Assert.AreEqual("Level 7", playLevelText.text);

            playLevelText.text = "STALE";
            view.SetLevel(7);
            Assert.AreEqual("STALE", playLevelText.text);

            view.SetLevel(8);
            Assert.AreEqual("Level 8", playLevelText.text);

            parentGo.SetActive(false);
            Assert.DoesNotThrow(() => view.SetLoginBadgeVisible(true));
            Assert.IsTrue(badgeRect.gameObject.activeSelf);
            Assert.IsFalse(GetField<Tween>(view, "_badgePulseTween").isAlive);
            Assert.AreEqual(Vector3.one, badgeRect.localScale);

            parentGo.SetActive(true);
            Assert.IsTrue(GetField<Tween>(view, "_badgePulseTween").isAlive);
            await UniTask.WaitUntil(() => badgeRect.localScale.x > 1f).Timeout(TimeSpan.FromSeconds(1));
            Assert.Greater(badgeRect.localScale.x, 1f);

            parentGo.SetActive(false);
            Assert.IsFalse(GetField<Tween>(view, "_badgePulseTween").isAlive);
            Assert.AreEqual(Vector3.one, badgeRect.localScale);

            parentGo.SetActive(true);
            view.SetLoginBadgeVisible(false);
            Assert.IsFalse(badgeRect.gameObject.activeSelf);
            Assert.AreEqual(Vector3.one, badgeRect.localScale);

            view.SetNoAdsVisible(false);
            view.SetStarterPackVisible(false);
            Assert.IsFalse(noAdsButton.gameObject.activeSelf);
            Assert.IsFalse(starterPackButton.gameObject.activeSelf);

            int playCount = 0;
            int loginCount = 0;
            int starterCount = 0;
            int noAdsCount = 0;
            view.PlayClicked += () => playCount++;
            view.LoginPopupClicked += () => loginCount++;
            view.StarterPackClicked += () => starterCount++;
            view.NoAdsClicked += () => noAdsCount++;

            playButton.onClick.Invoke();
            loginButton.onClick.Invoke();
            starterPackButton.onClick.Invoke();
            noAdsButton.onClick.Invoke();
            Assert.AreEqual(1, playCount);
            Assert.AreEqual(1, loginCount);
            Assert.AreEqual(1, starterCount);
            Assert.AreEqual(1, noAdsCount);

            parentGo.SetActive(false);
            playButton.onClick.Invoke();
            Assert.AreEqual(1, playCount);
        });

        [UnityTest]
        public IEnumerator SettingsTab_AudioHapticsLanguageDropdownAndPrivacy_SyncBidirectionally() => UniTask.ToCoroutine(async () =>
        {
            RectTransform canvas = CreateCanvas("SettingsCanvas");
            GameObject viewGo = CreateChildRect(canvas, "SettingsView");

            Button soundToggle = CreateButton(viewGo.transform, "SoundToggle");
            Image soundIcon = soundToggle.GetComponent<Image>();
            Slider soundSlider = CreateSlider(viewGo.transform, "SoundSlider");
            Button musicToggle = CreateButton(viewGo.transform, "MusicToggle");
            Image musicIcon = musicToggle.GetComponent<Image>();
            Slider musicSlider = CreateSlider(viewGo.transform, "MusicSlider");
            Button hapticsToggle = CreateButton(viewGo.transform, "HapticsToggle");
            Image hapticsIcon = hapticsToggle.GetComponent<Image>();
            Sprite onSprite = CreateSprite("OnSprite");
            Sprite offSprite = CreateSprite("OffSprite");
            TMP_Dropdown dropdown = CreateChildRect(viewGo.transform, "LanguageDropdown").AddComponent<TMP_Dropdown>();
            Button privacyButton = CreateButton(viewGo.transform, "PrivacyButton");

            SettingsTabView view = viewGo.AddComponent<SettingsTabView>();
            SetField(view, "_soundToggleButton", soundToggle);
            SetField(view, "_soundToggleIcon", soundIcon);
            SetField(view, "_soundSlider", soundSlider);
            SetField(view, "_musicToggleButton", musicToggle);
            SetField(view, "_musicToggleIcon", musicIcon);
            SetField(view, "_musicSlider", musicSlider);
            SetField(view, "_hapticsToggleButton", hapticsToggle);
            SetField(view, "_hapticsToggleIcon", hapticsIcon);
            SetField(view, "_toggleOnSprite", onSprite);
            SetField(view, "_toggleOffSprite", offSprite);
            SetField(view, "_languageDropdown", dropdown);
            SetField(view, "_privacyButton", privacyButton);

            FakeAudioService audio = new FakeAudioService
            {
                SfxMuted = false,
                SfxVolume = 0.75f,
                MusicMuted = true,
                MusicVolume = 0.4f
            };
            FakeHapticService haptics = new FakeHapticService { Enabled = false };
            FakeLocalizationService localization = new FakeLocalizationService(
                "vi",
                new[] { "en", "vi", "zh-Hans", "zh-Hant", "fr" });
            FakeConsentService consent = new FakeConsentService { RequiresPrivacyOptions = true };

            view.Bind(audio, haptics, localization, consent);

            Assert.AreSame(onSprite, soundIcon.sprite);
            Assert.AreEqual(0.75f, soundSlider.value, 0.001f);
            Assert.AreSame(offSprite, musicIcon.sprite);
            Assert.AreEqual(0.4f, musicSlider.value, 0.001f);
            Assert.AreSame(offSprite, hapticsIcon.sprite);
            Assert.IsTrue(privacyButton.gameObject.activeSelf);

            Assert.AreEqual(5, dropdown.options.Count);
            Assert.AreEqual("English", dropdown.options[0].text);
            Assert.AreEqual("Vietnamese", dropdown.options[1].text);
            Assert.AreEqual("Chinese (Hans)", dropdown.options[2].text);
            Assert.AreEqual("Chinese (Hant)", dropdown.options[3].text);
            Assert.AreNotEqual(dropdown.options[2].text, dropdown.options[3].text);
            Assert.AreEqual(1, dropdown.value);

            soundToggle.onClick.Invoke();
            Assert.IsTrue(audio.SfxMuted);
            Assert.AreSame(offSprite, soundIcon.sprite);

            soundSlider.value = 0.25f;
            Assert.AreEqual(0.25f, audio.SfxVolume, 0.001f);

            musicToggle.onClick.Invoke();
            Assert.IsFalse(audio.MusicMuted);
            Assert.AreSame(onSprite, musicIcon.sprite);

            musicSlider.value = 0.9f;
            Assert.AreEqual(0.9f, audio.MusicVolume, 0.001f);

            hapticsToggle.onClick.Invoke();
            Assert.IsTrue(haptics.Enabled);
            Assert.AreSame(onSprite, hapticsIcon.sprite);
            Assert.AreEqual(1, haptics.PlayedCount);
            Assert.AreEqual(HapticType.Light, haptics.LastPlayedType);

            hapticsToggle.onClick.Invoke();
            Assert.IsFalse(haptics.Enabled);
            Assert.AreSame(offSprite, hapticsIcon.sprite);
            Assert.AreEqual(1, haptics.PlayedCount);

            dropdown.value = 2;
            Assert.AreEqual("zh-Hans", localization.CurrentLocale);

            localization.SetLocale("zh-Hant");
            Assert.AreEqual(3, dropdown.value);

            localization.RejectedLocale = "fr";
            dropdown.value = 4;
            Assert.AreEqual("fr", localization.LastRequestedLocale);
            Assert.AreEqual("zh-Hant", localization.CurrentLocale);
            Assert.AreEqual(3, dropdown.value);

            UniTaskCompletionSource privacyGate = new UniTaskCompletionSource();
            consent.PendingPrivacyGate = privacyGate;
            privacyButton.onClick.Invoke();
            Assert.IsFalse(privacyButton.interactable);
            Assert.AreEqual(1, consent.ShowPrivacyCalls);

            privacyButton.onClick.Invoke();
            Assert.AreEqual(1, consent.ShowPrivacyCalls);

            consent.RequiresPrivacyOptions = false;
            privacyGate.TrySetResult();
            await UniTask.NextFrame();
            Assert.IsTrue(privacyButton.interactable);
            Assert.IsFalse(privacyButton.gameObject.activeSelf);

            consent.RequiresPrivacyOptions = true;
            view.Refresh();
            Assert.IsTrue(privacyButton.gameObject.activeSelf);

            view.Unbind();
            localization.SetLocale("en");
            Assert.AreEqual(3, dropdown.value);
            bool mutedBeforeClick = audio.SfxMuted;
            soundToggle.onClick.Invoke();
            Assert.AreEqual(mutedBeforeClick, audio.SfxMuted);
        });

        [UnityTest]
        public IEnumerator DailyWeeklyLoginPopup_ShowAsync_ClaimsDailyWeeklyAndHandlesDisableWithPopupQueue() => UniTask.ToCoroutine(async () =>
        {
            RectTransform canvas = CreateCanvas("LoginPopupCanvas");
            GameObject popupGo = CreateChildRect(canvas, "DailyWeeklyPopup");
            popupGo.SetActive(false);

            CanvasGroup backdrop = CreateChildRect(popupGo.transform, "Backdrop").AddComponent<CanvasGroup>();
            RectTransform cardRect = CreateChildRect(popupGo.transform, "Card").GetComponent<RectTransform>();
            Button closeButton = CreateButton(cardRect, "Close");
            GameObject dailyRoot = CreateChildRect(cardRect, "DailySection");
            TMP_Text dailyAmountText = CreateText(dailyRoot.transform, "DailyAmount");
            Button dailyClaimButton = CreateButton(dailyRoot.transform, "DailyClaim");
            GameObject dailyClaimedMark = CreateChildRect(dailyRoot.transform, "DailyClaimed");
            GameObject weeklyRoot = CreateChildRect(cardRect, "WeeklySection");
            Button weeklyClaimButton = CreateButton(weeklyRoot.transform, "WeeklyClaim");
            Button recoveryButton = CreateButton(weeklyRoot.transform, "Recovery");

            WeeklyDaySlotView[] shortSlots = CreateWeeklySlots(weeklyRoot.transform, 3);
            DailyWeeklyLoginPopupView popup = popupGo.AddComponent<DailyWeeklyLoginPopupView>();
            SetField(popup, "_backdropCanvasGroup", backdrop);
            SetField(popup, "_cardRect", cardRect);
            SetField(popup, "_closeButton", closeButton);
            SetField(popup, "_dailySectionRoot", dailyRoot);
            SetField(popup, "_dailyAmountText", dailyAmountText);
            SetField(popup, "_dailyClaimButton", dailyClaimButton);
            SetField(popup, "_dailyClaimedMark", dailyClaimedMark);
            SetField(popup, "_weeklySectionRoot", weeklyRoot);
            SetField(popup, "_weeklyDaySlots", shortSlots);
            SetField(popup, "_weeklyClaimButton", weeklyClaimButton);
            SetField(popup, "_streakRecoveryButton", recoveryButton);

            RewardConfig rewardConfig = CreateRewardConfig(7);
            FakeRewardService rewardService = new FakeRewardService
            {
                IsDailyEnabled = true,
                IsWeeklyEnabled = true,
                CanClaimDaily = true,
                CanClaimWeekly = true,
                WeeklyStreakDay = 3
            };
            AndroidBackHandler backHandler = new AndroidBackHandler();

            popup.Bind(rewardService, rewardConfig, backHandler);
            for (int i = 0; i < shortSlots.Length; i++)
            {
                Assert.IsTrue(shortSlots[i].ClaimedMark.activeSelf);
                Assert.IsFalse(shortSlots[i].CurrentHighlight.activeSelf);
            }

            WeeklyDaySlotView[] fullSlots = CreateWeeklySlots(weeklyRoot.transform, 7);
            SetField(popup, "_weeklyDaySlots", fullSlots);
            rewardService.WeeklyStreakDay = 0;
            popup.Bind(rewardService, rewardConfig, backHandler);

            Assert.IsTrue(popup.HasClaimableReward);
            Assert.AreEqual("100", dailyAmountText.text);

            List<string> eventOrder = new List<string>();
            popup.DailyClaimed += _ => eventOrder.Add("daily_claimed");
            popup.WeeklyClaimed += _ => eventOrder.Add("weekly_claimed");
            popup.ClaimableStateChanged += claimable => eventOrder.Add($"claimable:{claimable}");

            HomePopupQueue queue = new HomePopupQueue();
            bool followUpRan = false;
            queue.Enqueue("daily_weekly", ct => popup.ShowAsync(ct));
            queue.Enqueue("follow_up", _ =>
            {
                followUpRan = true;
                return UniTask.CompletedTask;
            });

            UniTask firstQueueRun = queue.ProcessAllAsync(CancellationToken.None);
            await UniTask.NextFrame();

            Assert.IsTrue(popup.IsOpen);
            Assert.IsTrue(popupGo.activeSelf);
            Assert.AreEqual(1, backHandler.ActivePopupCount);
            Assert.IsTrue(queue.IsProcessing);
            Assert.IsFalse(followUpRan);
            Assert.IsFalse(fullSlots[0].ClaimedMark.activeSelf);
            Assert.IsTrue(fullSlots[0].CurrentHighlight.activeSelf);

            dailyClaimButton.onClick.Invoke();
            Assert.IsFalse(dailyClaimButton.interactable);
            Assert.IsTrue(dailyClaimedMark.activeSelf);
            Assert.IsTrue(popup.HasClaimableReward);

            weeklyClaimButton.onClick.Invoke();
            Assert.IsFalse(weeklyClaimButton.interactable);
            Assert.IsFalse(popup.HasClaimableReward);
            Assert.IsTrue(fullSlots[0].ClaimedMark.activeSelf);
            Assert.IsFalse(fullSlots[0].CurrentHighlight.activeSelf);
            CollectionAssert.AreEqual(new[] { "daily_claimed", "weekly_claimed", "claimable:False" }, eventOrder);

            Assert.IsTrue(backHandler.HandleBack());
            await firstQueueRun.Timeout(TimeSpan.FromSeconds(2));

            Assert.IsFalse(popup.IsOpen);
            Assert.AreEqual(0, backHandler.ActivePopupCount);
            Assert.IsTrue(followUpRan);
            Assert.IsFalse(queue.IsProcessing);

            bool afterDisableRan = false;
            queue.Enqueue("daily_weekly", ct => popup.ShowAsync(ct));
            queue.Enqueue("after_disable", _ =>
            {
                afterDisableRan = true;
                return UniTask.CompletedTask;
            });

            UniTask secondQueueRun = queue.ProcessAllAsync(CancellationToken.None);
            await UniTask.NextFrame();
            Assert.IsTrue(popup.IsOpen);
            Assert.AreEqual(1, backHandler.ActivePopupCount);

            popupGo.SetActive(false);
            await secondQueueRun.Timeout(TimeSpan.FromSeconds(2));

            Assert.IsFalse(popup.IsOpen);
            Assert.AreEqual(0, backHandler.ActivePopupCount);
            Assert.IsTrue(afterDisableRan);
            Assert.IsFalse(queue.IsProcessing);
        });

        [UnityTest]
        public IEnumerator LevelDifficultyIntro_TiersSkipAndCancellation_CleansUpOverlay() => UniTask.ToCoroutine(async () =>
        {
            RectTransform canvas = CreateCanvas("IntroCanvas");
            GameObject viewGo = CreateChildRect(canvas, "IntroView");
            viewGo.SetActive(false);
            GameObject overlayRoot = CreateChildRect(viewGo.transform, "OverlayRoot");
            overlayRoot.SetActive(false);
            CanvasGroup backdrop = overlayRoot.AddComponent<CanvasGroup>();
            Button skipButton = CreateButton(overlayRoot.transform, "Skip");

            LevelDifficultyIntroView.TierVisual easyVisual = CreateTierVisual(overlayRoot.transform, "Easy");
            LevelDifficultyIntroView.TierVisual hardVisual = CreateTierVisual(overlayRoot.transform, "Hard");
            LevelDifficultyIntroView.TierVisual superHardVisual = CreateTierVisual(overlayRoot.transform, "SuperHard");

            LevelDifficultyIntroView view = viewGo.AddComponent<LevelDifficultyIntroView>();
            SetField(view, "_overlayRoot", overlayRoot);
            SetField(view, "_backdropCanvasGroup", backdrop);
            SetField(view, "_skipButton", skipButton);
            SetField(view, "_easyVisual", easyVisual);
            SetField(view, "_hardVisual", hardVisual);
            SetField(view, "_superHardVisual", superHardVisual);
            SetField(view, "_enterDuration", 0.04f);
            SetField(view, "_holdDuration", 0.04f);
            SetField(view, "_exitDuration", 0.04f);
            viewGo.SetActive(true);

            Assert.AreEqual(LevelDifficultyTier.Normal, LevelDifficultyIntroView.ResolveTier(0));
            Assert.AreEqual(LevelDifficultyTier.Easy, LevelDifficultyIntroView.ResolveTier(1));
            Assert.AreEqual(LevelDifficultyTier.Hard, LevelDifficultyIntroView.ResolveTier(2));
            Assert.AreEqual(LevelDifficultyTier.SuperHard, LevelDifficultyIntroView.ResolveTier(5));

            UniTask normalTask = view.PlayIntroAsync(LevelDifficultyTier.Normal, CancellationToken.None);
            Assert.AreEqual(UniTaskStatus.Succeeded, normalTask.Status);
            Assert.IsFalse(view.IsShowing);
            Assert.IsFalse(overlayRoot.activeSelf);

            UniTask easyTask = view.PlayIntroAsync(LevelDifficultyTier.Easy, CancellationToken.None);
            Assert.IsTrue(view.IsShowing);
            Assert.IsTrue(overlayRoot.activeSelf);
            Assert.IsTrue(easyVisual.Root.activeSelf);
            Assert.IsFalse(hardVisual.Root.activeSelf);
            Assert.IsFalse(superHardVisual.Root.activeSelf);
            await easyTask;
            Assert.IsFalse(view.IsShowing);
            Assert.IsFalse(overlayRoot.activeSelf);

            UniTask hardTask = view.PlayIntroAsync(LevelDifficultyTier.Hard, CancellationToken.None);
            Assert.IsFalse(easyVisual.Root.activeSelf);
            Assert.IsTrue(hardVisual.Root.activeSelf);
            Assert.IsFalse(superHardVisual.Root.activeSelf);
            await hardTask;
            Assert.IsFalse(overlayRoot.activeSelf);

            UniTask superHardTask = view.PlayIntroAsync(LevelDifficultyTier.SuperHard, CancellationToken.None);
            Assert.IsFalse(easyVisual.Root.activeSelf);
            Assert.IsFalse(hardVisual.Root.activeSelf);
            Assert.IsTrue(superHardVisual.Root.activeSelf);
            await superHardTask;
            Assert.IsFalse(overlayRoot.activeSelf);

            SetField(view, "_enterDuration", 0.35f);
            SetField(view, "_holdDuration", 0.5f);
            SetField(view, "_exitDuration", 0.1f);
            using (CancellationTokenSource enterCts = new CancellationTokenSource())
            {
                UniTask enterCancelTask = view.PlayIntroAsync(LevelDifficultyTier.Hard, enterCts.Token);
                await UniTask.NextFrame();
                Assert.IsTrue(view.IsShowing);
                enterCts.Cancel();

                await AssertCanceledAsync(enterCancelTask);
                Assert.IsFalse(view.IsShowing);
                Assert.IsFalse(overlayRoot.activeSelf);
                Assert.IsFalse(hardVisual.Root.activeSelf);
            }

            SetField(view, "_enterDuration", 0.03f);
            SetField(view, "_holdDuration", 0.6f);
            SetField(view, "_exitDuration", 0.05f);
            using (CancellationTokenSource holdCts = new CancellationTokenSource())
            {
                UniTask holdCancelTask = view.PlayIntroAsync(LevelDifficultyTier.SuperHard, holdCts.Token);
                await UniTask.Delay(70, ignoreTimeScale: true);
                Assert.IsTrue(view.IsShowing);
                holdCts.Cancel();

                await AssertCanceledAsync(holdCancelTask);
                Assert.IsFalse(view.IsShowing);
                Assert.IsFalse(overlayRoot.activeSelf);
                Assert.IsFalse(superHardVisual.Root.activeSelf);
            }

            SetField(view, "_enterDuration", 0.04f);
            SetField(view, "_holdDuration", 0.06f);
            SetField(view, "_exitDuration", 0.04f);
            UniTask activePlay = view.PlayIntroAsync(LevelDifficultyTier.Hard, CancellationToken.None);
            Assert.IsTrue(view.IsShowing);

            using (CancellationTokenSource preCanceledCts = new CancellationTokenSource())
            {
                preCanceledCts.Cancel();
                await AssertCanceledAsync(view.PlayIntroAsync(LevelDifficultyTier.Easy, preCanceledCts.Token));
            }

            Assert.AreEqual(UniTaskStatus.Pending, activePlay.Status);
            Assert.IsTrue(view.IsShowing);
            Assert.IsTrue(hardVisual.Root.activeSelf);

            await activePlay;
            Assert.IsFalse(view.IsShowing);
            Assert.IsFalse(overlayRoot.activeSelf);
            Assert.IsFalse(hardVisual.Root.activeSelf);
            Assert.IsFalse(easyVisual.Root.activeSelf);

            SetField(view, "_enterDuration", 0.03f);
            SetField(view, "_holdDuration", 2.5f);
            SetField(view, "_exitDuration", 0.03f);
            float startTime = Time.realtimeSinceStartup;
            UniTask skipTask = view.PlayIntroAsync(LevelDifficultyTier.Easy, CancellationToken.None);
            await UniTask.Delay(70, ignoreTimeScale: true);
            skipButton.onClick.Invoke();
            await skipTask;

            Assert.Less(Time.realtimeSinceStartup - startTime, 1f);
            Assert.IsFalse(view.IsShowing);
            Assert.IsFalse(overlayRoot.activeSelf);
        });

        [Test]
        public void GameplayHudAndBoosters_CountZeroSwitchesToAddAndBuyRequested()
        {
            RectTransform canvas = CreateCanvas("GameplayHudCanvas");
            GameObject hudGo = CreateChildRect(canvas, "GameplayHud");
            hudGo.SetActive(false);

            Button pauseButton = CreateButton(hudGo.transform, "Pause");
            TMP_Text levelText = CreateText(hudGo.transform, "LevelText");
            GameObject movesRoot = CreateChildRect(hudGo.transform, "MovesRoot");
            TMP_Text movesText = CreateText(movesRoot.transform, "MovesText");
            Button speedButton = CreateButton(hudGo.transform, "SpeedToggle");
            Image speedImage = speedButton.GetComponent<Image>();
            Sprite normalSprite = CreateSprite("NormalSpeed");
            Sprite fastSprite = CreateSprite("FastSpeed");

            GameObject slotHintGo = CreateChildRect(hudGo.transform, "SlotHint");
            slotHintGo.SetActive(false);
            Button hintButton = CreateButton(slotHintGo.transform, "HintBtn");
            TMP_Text hintCountText = CreateText(slotHintGo.transform, "HintCount");
            GameObject hintAddBadge = CreateChildRect(slotHintGo.transform, "HintAddBadge");
            BoosterOptionSlotView slotHint = slotHintGo.AddComponent<BoosterOptionSlotView>();
            SetField(slotHint, "_boosterId", "hint");
            SetField(slotHint, "_button", hintButton);
            SetField(slotHint, "_countBadgeRoot", null);
            SetField(slotHint, "_countText", hintCountText);
            SetField(slotHint, "_addBadgeRoot", hintAddBadge);
            slotHintGo.SetActive(true);

            GameObject slotEmptyGo = CreateChildRect(hudGo.transform, "SlotEmpty");
            slotEmptyGo.SetActive(false);
            Button emptyButton = CreateButton(slotEmptyGo.transform, "EmptyBtn");
            BoosterOptionSlotView slotEmpty = slotEmptyGo.AddComponent<BoosterOptionSlotView>();
            SetField(slotEmpty, "_boosterId", string.Empty);
            SetField(slotEmpty, "_button", emptyButton);
            slotEmptyGo.SetActive(true);

            GameObject slotLockedGo = CreateChildRect(hudGo.transform, "SlotLocked");
            slotLockedGo.SetActive(false);
            Button lockedButton = CreateButton(slotLockedGo.transform, "LockedBtn");
            GameObject lockedCountBadge = CreateChildRect(slotLockedGo.transform, "LockedCountBadge");
            TMP_Text lockedCountText = CreateText(lockedCountBadge.transform, "LockedCountText");
            GameObject lockedAddBadge = CreateChildRect(slotLockedGo.transform, "LockedAddBadge");
            GameObject lockedOverlay = CreateChildRect(slotLockedGo.transform, "LockedOverlay");
            BoosterOptionSlotView slotLocked = slotLockedGo.AddComponent<BoosterOptionSlotView>();
            SetField(slotLocked, "_boosterId", "shuffle");
            SetField(slotLocked, "_button", lockedButton);
            SetField(slotLocked, "_countBadgeRoot", lockedCountBadge);
            SetField(slotLocked, "_countText", lockedCountText);
            SetField(slotLocked, "_addBadgeRoot", lockedAddBadge);
            SetField(slotLocked, "_lockedOverlay", lockedOverlay);
            slotLockedGo.SetActive(true);

            GameplayHudView hud = hudGo.AddComponent<GameplayHudView>();
            SetField(hud, "_pauseButton", pauseButton);
            SetField(hud, "_levelText", levelText);
            SetField(hud, "_movesPillRoot", movesRoot);
            SetField(hud, "_movesText", movesText);
            SetField(hud, "_speedToggleButton", speedButton);
            SetField(hud, "_speedToggleImage", speedImage);
            SetField(hud, "_speedNormalSprite", normalSprite);
            SetField(hud, "_speedFastSprite", fastSprite);
            SetField(hud, "_speedNormalColor", Color.white);
            SetField(hud, "_speedFastColor", Color.yellow);
            SetField(hud, "_boosterSlots", new[] { slotHint, slotEmpty, slotLocked });
            hudGo.SetActive(true);

            int pauseClicks = 0;
            List<bool> speedEvents = new List<bool>();
            List<string> useRequests = new List<string>();
            List<string> buyRequests = new List<string>();
            hud.PauseClicked += () => pauseClicks++;
            hud.SpeedToggled += isFast => speedEvents.Add(isFast);
            hud.BoosterUseRequested += id => useRequests.Add(id);
            hud.BoosterBuyRequested += id => buyRequests.Add(id);

            hud.SetLevel(12);
            Assert.AreEqual("Level 12", levelText.text);

            hud.SetMoves(5);
            Assert.AreEqual("5", movesText.text);
            hud.SetMoves(-4);
            Assert.AreEqual("0", movesText.text);
            hud.SetMovesVisible(false);
            Assert.IsFalse(movesRoot.activeSelf);

            pauseButton.onClick.Invoke();
            Assert.AreEqual(1, pauseClicks);

            hud.SetFastSpeed(true, notify: false);
            Assert.IsTrue(hud.IsFastSpeed);
            Assert.AreSame(fastSprite, speedImage.sprite);
            Assert.AreEqual(Color.yellow, speedImage.color);
            Assert.AreEqual(0, speedEvents.Count);

            speedButton.onClick.Invoke();
            Assert.IsFalse(hud.IsFastSpeed);
            Assert.AreSame(normalSprite, speedImage.sprite);
            Assert.AreEqual(Color.white, speedImage.color);
            CollectionAssert.AreEqual(new[] { false }, speedEvents);

            using FakeInventoryService inventory = new FakeInventoryService();
            inventory.SetCount("hint", 1, "init");
            inventory.SetCount("shuffle", 2, "init");
            hud.BindBoosters(inventory);

            Assert.AreEqual(1, slotHint.Count);
            Assert.IsTrue(hintCountText.gameObject.activeSelf);
            Assert.AreEqual("1", hintCountText.text);
            Assert.IsFalse(hintAddBadge.activeSelf);

            hintButton.onClick.Invoke();
            CollectionAssert.AreEqual(new[] { "hint" }, useRequests);
            Assert.AreEqual(0, buyRequests.Count);

            inventory.SetCount("hint", 0, "consume");
            Assert.AreEqual(0, slotHint.Count);
            Assert.IsFalse(hintCountText.gameObject.activeSelf);
            Assert.IsTrue(hintAddBadge.activeSelf);

            hintButton.onClick.Invoke();
            Assert.AreEqual(1, useRequests.Count);
            CollectionAssert.AreEqual(new[] { "hint" }, buyRequests);

            emptyButton.onClick.Invoke();
            Assert.AreEqual(1, useRequests.Count);
            Assert.AreEqual(1, buyRequests.Count);

            slotLocked.SetLocked(true);
            Assert.IsTrue(slotLocked.IsLocked);
            Assert.IsTrue(lockedOverlay.activeSelf);
            Assert.IsFalse(lockedButton.interactable);

            lockedButton.onClick.Invoke();
            Assert.AreEqual(1, useRequests.Count);
            Assert.AreEqual(1, buyRequests.Count);

            slotLocked.SetLocked(false);
            Assert.IsTrue(lockedButton.interactable);
            lockedButton.onClick.Invoke();
            CollectionAssert.AreEqual(new[] { "hint", "shuffle" }, useRequests);
        }

        [UnityTest]
        public IEnumerator GameplayPausePopup_ShowHideAndBackHandler_DisablesRaycastsAndBlocksClicksWhileClosing() => UniTask.ToCoroutine(async () =>
        {
            RectTransform canvas = CreateCanvas("PauseCanvas");
            GameObject popupGo = CreateChildRect(canvas, "PausePopup");
            popupGo.SetActive(false);

            CanvasGroup backdrop = CreateChildRect(popupGo.transform, "Backdrop").AddComponent<CanvasGroup>();
            RectTransform cardRect = CreateChildRect(popupGo.transform, "Card").GetComponent<RectTransform>();
            Button closeButton = CreateButton(cardRect, "Close");
            Button soundToggle = CreateButton(cardRect, "SoundToggle");
            Slider soundSlider = CreateSlider(cardRect, "SoundSlider");
            Button musicToggle = CreateButton(cardRect, "MusicToggle");
            Button hapticsToggle = CreateButton(cardRect, "HapticsToggle");
            Button restartButton = CreateButton(cardRect, "Restart");
            Button homeButton = CreateButton(cardRect, "Home");
            UIGameFeelPreset preset = CreatePreset(popupShowDuration: 0.04f, popupHideDuration: 0.25f);

            GameplayPausePopupView popup = popupGo.AddComponent<GameplayPausePopupView>();
            SetField(popup, "_popupRoot", null);
            SetField(popup, "_backdropCanvasGroup", backdrop);
            SetField(popup, "_cardRect", cardRect);
            SetField(popup, "_closeButton", closeButton);
            SetField(popup, "_soundToggleButton", soundToggle);
            SetField(popup, "_soundSlider", soundSlider);
            SetField(popup, "_musicToggleButton", musicToggle);
            SetField(popup, "_hapticsToggleButton", hapticsToggle);
            SetField(popup, "_restartButton", restartButton);
            SetField(popup, "_homeButton", homeButton);
            SetField(popup, "_gameFeelPreset", preset);

            FakeAudioService audio = new FakeAudioService { SfxMuted = false, SfxVolume = 0.8f, MusicMuted = false, MusicVolume = 0.5f };
            FakeHapticService haptics = new FakeHapticService { Enabled = true };
            AndroidBackHandler backHandler = new AndroidBackHandler();

            int resumedCount = 0;
            int restartCount = 0;
            int homeCount = 0;
            popup.Resumed += () => resumedCount++;
            popup.RestartRequested += () => restartCount++;
            popup.HomeRequested += () => homeCount++;

            popup.Bind(audio, haptics, backHandler);
            popup.Show();

            Assert.IsTrue(popupGo.activeSelf);
            Assert.IsTrue(popup.IsOpen);
            Assert.AreEqual(1, backHandler.ActivePopupCount);
            Assert.IsTrue(backdrop.blocksRaycasts);

            soundToggle.onClick.Invoke();
            Assert.IsTrue(audio.SfxMuted);
            soundSlider.value = 0.6f;
            Assert.AreEqual(0.6f, audio.SfxVolume, 0.001f);
            Assert.IsFalse(audio.SfxMuted);

            Assert.IsTrue(backHandler.HandleBack());
            Assert.AreEqual(1, resumedCount);
            Assert.IsFalse(popup.IsOpen);
            Assert.AreEqual(0, backHandler.ActivePopupCount);
            Assert.IsFalse(backdrop.blocksRaycasts);
            Assert.IsTrue(popupGo.activeSelf);

            soundToggle.onClick.Invoke();
            musicToggle.onClick.Invoke();
            hapticsToggle.onClick.Invoke();
            soundSlider.value = 0.1f;
            restartButton.onClick.Invoke();
            homeButton.onClick.Invoke();

            Assert.IsFalse(audio.SfxMuted);
            Assert.IsFalse(audio.MusicMuted);
            Assert.IsTrue(haptics.Enabled);
            Assert.AreEqual(0.6f, audio.SfxVolume, 0.001f);
            Assert.AreEqual(0, restartCount);
            Assert.AreEqual(0, homeCount);

            await UniTask.WaitUntil(() => !popupGo.activeSelf).Timeout(TimeSpan.FromSeconds(1));
            Assert.IsFalse(popupGo.activeSelf);

            popup.Show();
            Assert.IsTrue(popup.IsOpen);
            Assert.AreEqual(1, backHandler.ActivePopupCount);
            restartButton.onClick.Invoke();
            Assert.AreEqual(1, restartCount);
            Assert.IsFalse(popup.IsOpen);
            Assert.AreEqual(0, backHandler.ActivePopupCount);

            popup.Show();
            homeButton.onClick.Invoke();
            Assert.AreEqual(1, homeCount);
            Assert.IsFalse(popup.IsOpen);
            Assert.AreEqual(0, backHandler.ActivePopupCount);
        });

        [UnityTest]
        public IEnumerator WinPopup_TwoPhaseRewardToNavigation_AndChildRootDisableCleanup() => UniTask.ToCoroutine(async () =>
        {
            RectTransform canvas = CreateCanvas("WinCanvas");
            GameObject parentGo = CreateChildRect(canvas, "WinParent");
            GameObject viewGo = CreateChildRect(parentGo.transform, "WinView");
            viewGo.SetActive(false);
            GameObject popupRoot = CreateChildRect(viewGo.transform, "PopupRoot");
            popupRoot.SetActive(false);

            CanvasGroup backdrop = CreateChildRect(popupRoot.transform, "Backdrop").AddComponent<CanvasGroup>();
            RectTransform cardRect = CreateChildRect(popupRoot.transform, "Card").GetComponent<RectTransform>();
            CanvasGroup rewardGroup = CreateChildRect(cardRect, "RewardGroup").AddComponent<CanvasGroup>();
            Button adButton = CreateButton(rewardGroup.transform, "AdReward");
            TMP_Text adAmountText = CreateText(adButton.transform, "AdAmount");
            Button claimButton = CreateButton(rewardGroup.transform, "ClaimReward");
            TMP_Text baseAmountText = CreateText(claimButton.transform, "BaseAmount");
            CanvasGroup navGroup = CreateChildRect(cardRect, "NavGroup").AddComponent<CanvasGroup>();
            Button nextButton = CreateButton(navGroup.transform, "NextLevel");
            Button homeButton = CreateButton(navGroup.transform, "Home");

            WinPopupView view = viewGo.AddComponent<WinPopupView>();
            SetField(view, "_popupRoot", popupRoot);
            SetField(view, "_backdropCanvasGroup", backdrop);
            SetField(view, "_cardRect", cardRect);
            SetField(view, "_rewardGroup", rewardGroup);
            SetField(view, "_adRewardButton", adButton);
            SetField(view, "_adRewardAmountText", adAmountText);
            SetField(view, "_claimRewardButton", claimButton);
            SetField(view, "_baseRewardAmountText", baseAmountText);
            SetField(view, "_navigationGroup", navGroup);
            SetField(view, "_nextLevelButton", nextButton);
            SetField(view, "_homeButton", homeButton);
            SetField(view, "_phaseFadeDuration", 0.05f);
            viewGo.SetActive(true);

            int adRequests = 0;
            int baseClaims = 0;
            int nextClicks = 0;
            int homeClicks = 0;
            view.AdRewardRequested += () => adRequests++;
            view.BaseRewardClaimed += () => baseClaims++;
            view.NextLevelClicked += () => nextClicks++;
            view.HomeClicked += () => homeClicks++;

            view.Show(baseReward: 100, adReward: 300, isAdAvailable: true);
            Assert.IsTrue(view.IsOpen);
            Assert.IsFalse(view.IsNavigationPhase);
            Assert.IsTrue(popupRoot.activeSelf);
            Assert.AreEqual("100", baseAmountText.text);
            Assert.AreEqual("300", adAmountText.text);
            Assert.IsTrue(rewardGroup.gameObject.activeSelf);
            Assert.IsTrue(rewardGroup.interactable);
            Assert.IsFalse(navGroup.gameObject.activeSelf);

            nextButton.onClick.Invoke();
            Assert.AreEqual(0, nextClicks);

            claimButton.onClick.Invoke();
            adButton.onClick.Invoke();
            Assert.AreEqual(1, baseClaims);
            Assert.AreEqual(1, adRequests);

            view.RevealNavigation();
            Assert.IsTrue(view.IsNavigationPhase);
            Assert.IsFalse(rewardGroup.interactable);
            nextButton.onClick.Invoke();
            Assert.AreEqual(0, nextClicks);

            await UniTask.WaitUntil(() => navGroup.gameObject.activeSelf && navGroup.interactable)
                .Timeout(TimeSpan.FromSeconds(1));
            Assert.IsFalse(rewardGroup.gameObject.activeSelf);
            Assert.IsTrue(navGroup.gameObject.activeSelf);
            Assert.IsTrue(navGroup.interactable);
            Assert.AreEqual(1f, navGroup.alpha, 0.001f);

            claimButton.onClick.Invoke();
            Assert.AreEqual(1, baseClaims);
            nextButton.onClick.Invoke();
            homeButton.onClick.Invoke();
            Assert.AreEqual(1, nextClicks);
            Assert.AreEqual(1, homeClicks);

            view.Show(baseReward: 50, adReward: 0, isAdAvailable: false);
            Assert.IsTrue(view.IsOpen);
            Assert.IsFalse(view.IsNavigationPhase);
            Assert.AreEqual("50", baseAmountText.text);
            Assert.IsFalse(adButton.gameObject.activeSelf);
            Assert.IsTrue(rewardGroup.gameObject.activeSelf);
            Assert.IsTrue(rewardGroup.interactable);
            Assert.IsFalse(navGroup.gameObject.activeSelf);

            claimButton.onClick.Invoke();
            Assert.AreEqual(2, baseClaims);

            parentGo.SetActive(false);
            Assert.IsFalse(view.IsOpen);
            Assert.IsFalse(popupRoot.activeSelf);
        });

        [UnityTest]
        public IEnumerator LosePopup_TwoPhaseReviveToFinalLose_AndErrorShakeGating() => UniTask.ToCoroutine(async () =>
        {
            RectTransform canvas = CreateCanvas("LoseCanvas");
            GameObject viewGo = CreateChildRect(canvas, "LoseView");
            viewGo.SetActive(false);
            GameObject popupRoot = CreateChildRect(viewGo.transform, "PopupRoot");
            popupRoot.SetActive(false);

            CanvasGroup backdrop = CreateChildRect(popupRoot.transform, "Backdrop").AddComponent<CanvasGroup>();
            RectTransform cardRect = CreateChildRect(popupRoot.transform, "Card").GetComponent<RectTransform>();
            CanvasGroup reviveGroup = CreateChildRect(cardRect, "ReviveGroup").AddComponent<CanvasGroup>();
            Button payButton = CreateButton(reviveGroup.transform, "PayContinue");
            TMP_Text payCostText = CreateText(payButton.transform, "PayCost");
            Button adButton = CreateButton(reviveGroup.transform, "AdContinue");
            Button giveUpButton = CreateButton(reviveGroup.transform, "GiveUp");
            CanvasGroup navGroup = CreateChildRect(cardRect, "NavGroup").AddComponent<CanvasGroup>();
            Button retryButton = CreateButton(navGroup.transform, "Retry");
            Button homeButton = CreateButton(navGroup.transform, "Home");
            UIGameFeelPreset preset = CreatePreset(popupShowDuration: 0.03f, errorShakeDuration: 0.5f);

            LosePopupView view = viewGo.AddComponent<LosePopupView>();
            SetField(view, "_popupRoot", popupRoot);
            SetField(view, "_backdropCanvasGroup", backdrop);
            SetField(view, "_cardRect", cardRect);
            SetField(view, "_reviveGroup", reviveGroup);
            SetField(view, "_payContinueButton", payButton);
            SetField(view, "_payCostText", payCostText);
            SetField(view, "_adContinueButton", adButton);
            SetField(view, "_giveUpButton", giveUpButton);
            SetField(view, "_navigationGroup", navGroup);
            SetField(view, "_retryButton", retryButton);
            SetField(view, "_homeButton", homeButton);
            SetField(view, "_phaseFadeDuration", 0.05f);
            SetField(view, "_gameFeelPreset", preset);
            viewGo.SetActive(true);

            int paidRequests = 0;
            int adRequests = 0;
            int declinedCount = 0;
            int retryClicks = 0;
            int homeClicks = 0;
            view.PaidReviveRequested += () => paidRequests++;
            view.AdReviveRequested += () => adRequests++;
            view.ReviveDeclined += () => declinedCount++;
            view.RetryClicked += () => retryClicks++;
            view.HomeClicked += () => homeClicks++;

            Vector3 payRestLocalPos = payButton.transform.localPosition;
            view.ShowReviveOffer(paidCost: 250, canAffordPaid: true, isAdAvailable: true);
            Assert.IsTrue(view.IsOpen);
            Assert.IsTrue(view.IsRevivePhase);
            Assert.AreEqual("250", payCostText.text);
            Assert.IsTrue(reviveGroup.gameObject.activeSelf);
            Assert.IsFalse(navGroup.gameObject.activeSelf);

            payButton.onClick.Invoke();
            adButton.onClick.Invoke();
            Assert.AreEqual(1, paidRequests);
            Assert.AreEqual(1, adRequests);

            view.PlayPaidErrorFeedback();
            Assert.IsTrue(GetField<Tween>(view, "_paidErrorShakeTween").isAlive);
            await UniTask.WaitUntil(() => payButton.transform.localPosition != payRestLocalPos)
                .Timeout(TimeSpan.FromSeconds(1));

            giveUpButton.onClick.Invoke();
            giveUpButton.onClick.Invoke();
            Assert.AreEqual(1, declinedCount);
            Assert.IsFalse(view.IsRevivePhase);
            Assert.AreEqual(payRestLocalPos, payButton.transform.localPosition);
            Assert.IsFalse(GetField<Tween>(view, "_paidErrorShakeTween").isAlive);

            await UniTask.WaitUntil(() => navGroup.gameObject.activeSelf && navGroup.interactable)
                .Timeout(TimeSpan.FromSeconds(1));
            Assert.IsFalse(reviveGroup.gameObject.activeSelf);
            Assert.IsTrue(navGroup.gameObject.activeSelf);
            Assert.IsTrue(navGroup.interactable);

            view.PlayPaidErrorFeedback();
            Assert.IsFalse(GetField<Tween>(view, "_paidErrorShakeTween").isAlive);

            retryButton.onClick.Invoke();
            homeButton.onClick.Invoke();
            Assert.AreEqual(1, retryClicks);
            Assert.AreEqual(1, homeClicks);

            view.Hide();
            Assert.IsFalse(view.IsOpen);
            Assert.IsFalse(popupRoot.activeSelf);

            view.ShowFinalLose();
            Assert.IsTrue(view.IsOpen);
            Assert.IsFalse(view.IsRevivePhase);
            Assert.IsTrue(popupRoot.activeSelf);
            Assert.IsFalse(reviveGroup.gameObject.activeSelf);
            Assert.IsTrue(navGroup.gameObject.activeSelf);
            Assert.IsTrue(navGroup.interactable);
            Assert.AreEqual(1f, navGroup.alpha, 0.001f);

            retryButton.onClick.Invoke();
            Assert.AreEqual(2, retryClicks);
        });

        private RectTransform CreateCanvas(string name)
        {
            GameObject go = Track(new GameObject(name, typeof(RectTransform), typeof(Canvas)));
            Canvas canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(1080f, 1920f);
            return rect;
        }

        private static GameObject CreateChildRect(Transform parent, string name)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static Image CreateImage(Transform parent, string name)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            return go.GetComponent<Image>();
        }

        private static TMP_Text CreateText(Transform parent, string name)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            return go.GetComponent<TextMeshProUGUI>();
        }

        private static Button CreateButton(Transform parent, string name)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            return go.GetComponent<Button>();
        }

        private static Slider CreateSlider(Transform parent, string name)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Slider));
            go.transform.SetParent(parent, false);
            return go.GetComponent<Slider>();
        }

        private Sprite CreateSprite(string name)
        {
            Texture2D tex = Track(new Texture2D(2, 2));
            tex.name = name + "_Tex";
            Sprite sprite = Track(Sprite.Create(tex, new Rect(0f, 0f, 2f, 2f), new Vector2(0.5f, 0.5f)));
            sprite.name = name;
            return sprite;
        }

        private UIGameFeelPreset CreatePreset(
            float? progressFillDuration = null,
            float? counterRollDuration = null,
            float? popupShowDuration = null,
            float? popupHideDuration = null,
            float? errorShakeDuration = null)
        {
            UIGameFeelPreset preset = Track(ScriptableObject.CreateInstance<UIGameFeelPreset>());
            if (progressFillDuration.HasValue)
            {
                SetField(preset, "_progressFillDuration", progressFillDuration.Value);
            }

            if (counterRollDuration.HasValue)
            {
                SetField(preset, "_counterRollDuration", counterRollDuration.Value);
            }

            if (popupShowDuration.HasValue)
            {
                SetField(preset, "_popupShowDuration", popupShowDuration.Value);
            }

            if (popupHideDuration.HasValue)
            {
                SetField(preset, "_popupHideDuration", popupHideDuration.Value);
            }

            if (errorShakeDuration.HasValue)
            {
                SetField(preset, "_errorShakeDuration", errorShakeDuration.Value);
            }

            return preset;
        }

        private RewardConfig CreateRewardConfig(int weeklyDayCount)
        {
            RewardConfig config = Track(ScriptableObject.CreateInstance<RewardConfig>());
            List<RewardGrant> dailyRewards = new List<RewardGrant> { new RewardGrant("coin", 100, true) };
            List<WeeklyDayReward> weeklyDays = new List<WeeklyDayReward>(weeklyDayCount);
            for (int day = 1; day <= weeklyDayCount; day++)
            {
                weeklyDays.Add(new WeeklyDayReward
                {
                    dayNumber = day,
                    grants = new List<RewardGrant> { new RewardGrant("coin", day * 50, true) }
                });
            }

            SetField(config, "_dailyEnabled", true);
            SetField(config, "_dailyRewards", dailyRewards);
            SetField(config, "_weeklyEnabled", true);
            SetField(config, "_weeklyDays", weeklyDays);
            return config;
        }

        private static MainMenuNavigationView.TabSlot CreateTabSlot(Transform parent, string name)
        {
            Button button = CreateButton(parent, name);
            RectTransform iconRect = CreateChildRect(button.transform, name + "_Icon").GetComponent<RectTransform>();
            GameObject indicator = CreateChildRect(button.transform, name + "_Indicator");
            return new MainMenuNavigationView.TabSlot
            {
                Button = button,
                Root = button.GetComponent<RectTransform>(),
                IconRect = iconRect,
                ActiveIndicator = indicator
            };
        }

        private static WeeklyDaySlotView[] CreateWeeklySlots(Transform parent, int count)
        {
            WeeklyDaySlotView[] slots = new WeeklyDaySlotView[count];
            for (int i = 0; i < count; i++)
            {
                RectTransform root = CreateChildRect(parent, $"DaySlot_{i + 1}").GetComponent<RectTransform>();
                slots[i] = new WeeklyDaySlotView
                {
                    Root = root,
                    RewardIconImage = CreateImage(root, "Icon"),
                    AmountText = CreateText(root, "Amount"),
                    ClaimedMark = CreateChildRect(root, "Claimed"),
                    CurrentHighlight = CreateChildRect(root, "Current")
                };
            }

            return slots;
        }

        private static LevelDifficultyIntroView.TierVisual CreateTierVisual(Transform parent, string name)
        {
            GameObject root = CreateChildRect(parent, name + "_Root");
            root.SetActive(false);
            return new LevelDifficultyIntroView.TierVisual
            {
                Root = root,
                RibbonRect = CreateChildRect(root.transform, "Ribbon").GetComponent<RectTransform>(),
                CharacterRect = CreateChildRect(root.transform, "Character").GetComponent<RectTransform>(),
                TitleRect = CreateChildRect(root.transform, "Title").GetComponent<RectTransform>()
            };
        }

        private T Track<T>(T obj) where T : UnityEngine.Object
        {
            _createdObjects.Add(obj);
            return obj;
        }

        private static void SetField(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, $"Field '{fieldName}' not found on {target.GetType().Name}");
            field.SetValue(target, value);
        }

        private static T GetField<T>(object target, string fieldName)
        {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, $"Field '{fieldName}' not found on {target.GetType().Name}");
            return (T)field.GetValue(target);
        }

        private static async UniTask AssertCanceledAsync(UniTask task)
        {
            try
            {
                await task;
            }
            catch (OperationCanceledException)
            {
                return;
            }

            Assert.Fail("Expected OperationCanceledException.");
        }

        private sealed class FakeEconomyService : IEconomyService, IDisposable
        {
            private readonly Dictionary<string, ObservableProperty<long>> _balances =
                new Dictionary<string, ObservableProperty<long>>(StringComparer.OrdinalIgnoreCase);

            public long GetBalance(string currencyId) => GetOrCreate(currencyId).Value;

            public bool CanAfford(Cost cost) => GetBalance(cost.currencyId) >= cost.amount;

            public bool TrySpend(Cost cost, string source)
            {
                if (!CanAfford(cost))
                {
                    return false;
                }

                GetOrCreate(cost.currencyId).Value -= cost.amount;
                return true;
            }

            public void Grant(string currencyId, long amount, string source) => GetOrCreate(currencyId).Value += amount;

            public void SetBalance(string currencyId, long amount, string source) => GetOrCreate(currencyId).Value = amount;

            public IReadOnlyObservableProperty<long> ObserveBalance(string currencyId) => GetOrCreate(currencyId);

            public void Dispose()
            {
                foreach (ObservableProperty<long> prop in _balances.Values)
                {
                    prop.Dispose();
                }

                _balances.Clear();
            }

            private ObservableProperty<long> GetOrCreate(string currencyId)
            {
                if (!_balances.TryGetValue(currencyId, out ObservableProperty<long> property))
                {
                    property = new ObservableProperty<long>(0L);
                    _balances[currencyId] = property;
                }

                return property;
            }
        }

        private sealed class FakeInventoryService : IInventoryService, IDisposable
        {
            private readonly Dictionary<string, ObservableProperty<int>> _counts =
                new Dictionary<string, ObservableProperty<int>>(StringComparer.OrdinalIgnoreCase);

            public int GetCount(string itemId) => GetOrCreate(itemId).Value;

            public void Add(string itemId, int amount, string source) => GetOrCreate(itemId).Value += amount;

            public bool TryConsume(string itemId, int amount, string source)
            {
                ObservableProperty<int> prop = GetOrCreate(itemId);
                if (prop.Value < amount)
                {
                    return false;
                }

                prop.Value -= amount;
                return true;
            }

            public void SetCount(string itemId, int count, string source) => GetOrCreate(itemId).Value = count;

            public IReadOnlyObservableProperty<int> ObserveCount(string itemId) => GetOrCreate(itemId);

            public void Dispose()
            {
                foreach (ObservableProperty<int> prop in _counts.Values)
                {
                    prop.Dispose();
                }

                _counts.Clear();
            }

            private ObservableProperty<int> GetOrCreate(string itemId)
            {
                if (!_counts.TryGetValue(itemId, out ObservableProperty<int> property))
                {
                    property = new ObservableProperty<int>(0);
                    _counts[itemId] = property;
                }

                return property;
            }
        }

        private sealed class FakeAudioService : IAudioService
        {
            public float MasterVolume { get; set; } = 1f;
            public float MusicVolume { get; set; } = 1f;
            public float SfxVolume { get; set; } = 1f;
            public bool MusicMuted { get; set; }
            public bool SfxMuted { get; set; }

            public void PlayMusic(AudioClip clip, bool loop = true) { }
            public void StopMusic() { }
            public void PlaySfx(AudioClip clip, float volumeScale = 1f) { }
            public void SetSuspended(string reason, bool suspended) { }
        }

        private sealed class FakeHapticService : IHapticService
        {
            public bool Enabled { get; set; }
            public int PlayedCount { get; private set; }
            public HapticType LastPlayedType { get; private set; }

            public void Play(HapticType type)
            {
                PlayedCount++;
                LastPlayedType = type;
            }
        }

        private sealed class FakeLocalizationService : ILocalizationService
        {
            public FakeLocalizationService(string initialLocale, IReadOnlyList<string> supportedLocales)
            {
                CurrentLocale = initialLocale;
                SupportedLocales = supportedLocales;
            }

            public string CurrentLocale { get; private set; }
            public IReadOnlyList<string> SupportedLocales { get; }
            public string RejectedLocale { get; set; }
            public string LastRequestedLocale { get; private set; }
            public event Action LocaleChanged;

            public string Get(string key) => key;
            public string Get(string key, params object[] args) => key;

            public void SetLocale(string localeCode)
            {
                LastRequestedLocale = localeCode;
                if (!string.IsNullOrEmpty(RejectedLocale) &&
                    string.Equals(RejectedLocale, localeCode, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                if (string.Equals(CurrentLocale, localeCode, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                CurrentLocale = localeCode;
                LocaleChanged?.Invoke();
            }
        }

        private sealed class FakeConsentService : IConsentService
        {
            public bool RequiresPrivacyOptions { get; set; }
            public ConsentStatus Status { get; set; } = ConsentStatus.Obtained;
            public int ShowPrivacyCalls { get; private set; }
            public UniTaskCompletionSource PendingPrivacyGate { get; set; }

            public UniTask<ConsentStatus> RequestConsentAsync(CancellationToken ct) => UniTask.FromResult(Status);

            public async UniTask ShowPrivacyOptionsAsync(CancellationToken ct)
            {
                ShowPrivacyCalls++;
                if (PendingPrivacyGate != null)
                {
                    await PendingPrivacyGate.Task.AttachExternalCancellation(ct);
                }
            }
        }

        private sealed class FakeRewardService : IRewardService
        {
            public bool IsDailyEnabled { get; set; }
            public bool IsWeeklyEnabled { get; set; }
            public bool CanClaimDaily { get; set; }
            public bool CanClaimWeekly { get; set; }
            public bool CanRecoverWeeklyStreak { get; set; }
            public int WeeklyStreakDay { get; set; }

            public IReadOnlyList<RewardGrant> ClaimDaily()
            {
                if (!CanClaimDaily)
                {
                    return Array.Empty<RewardGrant>();
                }

                CanClaimDaily = false;
                return new[] { new RewardGrant("coin", 100, true) };
            }

            public IReadOnlyList<RewardGrant> ClaimWeekly()
            {
                if (!CanClaimWeekly)
                {
                    return Array.Empty<RewardGrant>();
                }

                CanClaimWeekly = false;
                WeeklyStreakDay++;
                return new[] { new RewardGrant("coin", 50, true) };
            }

            public bool TryRecoverWeeklyStreak(string source)
            {
                if (!CanRecoverWeeklyStreak)
                {
                    return false;
                }

                CanRecoverWeeklyStreak = false;
                CanClaimWeekly = true;
                return true;
            }
        }
    }
}
