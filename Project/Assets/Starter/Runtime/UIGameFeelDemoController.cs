using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using PrimeTween;
using PuzzleKit.Core;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PuzzleKit.Starter
{
    public sealed class UIGameFeelDemoController : MonoBehaviour
    {
        private const string CoinId = "coin";
        private const string GemId = "gem";
        private const string GemPackProductId = "gem_pack_100";
        private const string RemoveAdsProductId = "remove_ads";
        private const long InitialCoins = 1000;
        private const long InitialGems = 50;
        private const long PlayRewardCoins = 150;
        private const long ExchangeGemCost = 10;
        private const long ExchangeCoinGrant = 500;
        private const int FlyTokenCount = 6;

        [SerializeField] private SaveConfig _saveConfig;
        [SerializeField] private CurrencyConfig _currencyConfig;
        [SerializeField] private ShopConfig _shopConfig;
        [SerializeField] private AudioConfig _audioConfig;
        [SerializeField] private LocalizationConfig _localizationConfig;
        [SerializeField] private IapConfig _iapConfig;
        [SerializeField] private PopupPriorityConfig _popupPriorityConfig;
        [SerializeField] private UIGameFeelPreset _gameFeelPreset;
        [SerializeField] private AudioSource _musicSource;
        [SerializeField] private AudioSource _sfxSource;
#if PUZZLEKIT_DEBUG || DEBUG
        [SerializeField] private DebugOverlay _debugOverlay;
#endif

        [SerializeField] private TMP_Text _levelText;
        [SerializeField] private TMP_Text _coinText;
        [SerializeField] private TMP_Text _gemText;
        [SerializeField] private RectTransform _coinPill;
        [SerializeField] private RectTransform _gemPill;
        [SerializeField] private UnityEngine.UI.Button _addCoinButton;
        [SerializeField] private UnityEngine.UI.Button _addGemButton;

        [SerializeField] private GameObject[] _tabPanels;
        [SerializeField] private CanvasGroup[] _tabCanvasGroups;
        [SerializeField] private UnityEngine.UI.Button[] _tabButtons;
        [SerializeField] private TMP_Text[] _tabButtonLabels;
        [SerializeField] private RectTransform _tabIndicator;

        [SerializeField] private TMP_Text _heroTitleText;
        [SerializeField] private TMP_Text _heroLevelBadgeText;
        [SerializeField] private TMP_Text _progressPercentText;
        [SerializeField] private UnityEngine.UI.Image _progressFillImage;
        [SerializeField] private UnityEngine.UI.Button _progressBoostButton;
        [SerializeField] private UnityEngine.UI.Button _playButton;
        [SerializeField] private TMP_Text _playButtonLabel;
        [SerializeField] private RectTransform _playButtonRect;
        [SerializeField] private UnityEngine.UI.Button _dailyRewardCardButton;
        [SerializeField] private TMP_Text _dailyRewardCardLabel;
        [SerializeField] private UnityEngine.UI.Button _specialDealCardButton;
        [SerializeField] private UnityEngine.UI.Button _popupQueueCardButton;
        [SerializeField] private UnityEngine.UI.Button _errorShakeCardButton;
        [SerializeField] private RectTransform _errorShakeCardRect;

        [SerializeField] private TMP_Text _shopHeaderText;
        [SerializeField] private UnityEngine.UI.Button _exchangeGemToCoinButton;
        [SerializeField] private RectTransform _exchangeCardRect;
        [SerializeField] private UnityEngine.UI.Button _buyGemsButton;
        [SerializeField] private RectTransform _buyGemsCardRect;
        [SerializeField] private UnityEngine.UI.Button _removeAdsButton;
        [SerializeField] private TMP_Text _removeAdsTitleText;
        [SerializeField] private TMP_Text _removeAdsPriceText;
        [SerializeField] private UnityEngine.UI.Button _restorePurchasesButton;
        [SerializeField] private TMP_Text _restorePurchasesLabel;

        [SerializeField] private TMP_Text _settingsHeaderText;
        [SerializeField] private TMP_Text _musicLabel;
        [SerializeField] private UnityEngine.UI.Toggle _musicToggle;
        [SerializeField] private UnityEngine.UI.Slider _musicSlider;
        [SerializeField] private TMP_Text _sfxLabel;
        [SerializeField] private UnityEngine.UI.Toggle _sfxToggle;
        [SerializeField] private UnityEngine.UI.Slider _sfxSlider;
        [SerializeField] private TMP_Text _hapticsLabel;
        [SerializeField] private UnityEngine.UI.Toggle _hapticsToggle;
        [SerializeField] private TMP_Text _languageLabel;
        [SerializeField] private TMP_Text _languageValueText;
        [SerializeField] private UnityEngine.UI.Button _languageButton;
        [SerializeField] private UnityEngine.UI.Button _privacyButton;
        [SerializeField] private TMP_Text _privacyButtonLabel;

        [SerializeField] private CanvasGroup _toastCanvasGroup;
        [SerializeField] private RectTransform _toastRect;
        [SerializeField] private TMP_Text _toastText;

        [SerializeField] private GameObject _popupOverlayRoot;
        [SerializeField] private CanvasGroup _popupBackdropCanvasGroup;
        [SerializeField] private RectTransform _popupCardRect;
        [SerializeField] private UnityEngine.UI.Image _popupHeaderRibbon;
        [SerializeField] private TMP_Text _popupTitleText;
        [SerializeField] private TMP_Text _popupBodyText;
        [SerializeField] private UnityEngine.UI.Button _popupPrimaryButton;
        [SerializeField] private TMP_Text _popupPrimaryLabel;
        [SerializeField] private UnityEngine.UI.Button _popupCloseButton;

        [SerializeField] private RectTransform _flyFxContainer;
        [SerializeField] private Sprite _roundedPillSprite;

        private MessageBus _messageBus;
        private AnalyticsService _analyticsService;
        private JsonSaveService _saveService;
        private EconomyService _economyService;
        private InventoryService _inventoryService;
        private AudioService _audioService;
        private HapticService _hapticService;
        private CsvLocalizationService _localizationService;
        private FakeIapService _iapService;
        private FakeConsentService _consentService;
        private HomePopupQueue _popupQueue;
        private AndroidBackHandler _androidBackHandler;
        private UIGameFeelPreset _runtimePreset;
        private CancellationTokenSource _cts;

        private int _activeTabIndex;
        private int _currentLevel = 1;
        private float _progressValue = 0.35f;
        private long _displayedCoins;
        private long _displayedGems;
        private bool _isPopupAnimating;
        private UniTaskCompletionSource<bool> _activePopupTcs;
        private IDisposable _activePopupBackToken;
        private Tween _tabIndicatorTween;
        private Tween _coinRollTween;
        private Tween _gemRollTween;
        private Tween _progressTween;
        private Tween _toastTween;
        private CancellationTokenSource _toastCts;

        public int ActiveTabIndex => _activeTabIndex;
        public int CurrentLevel => _currentLevel;
        public long CoinBalance => _economyService != null ? _economyService.GetBalance(CoinId) : 0;
        public long GemBalance => _economyService != null ? _economyService.GetBalance(GemId) : 0;
        public string CurrentLocale => _localizationService != null ? _localizationService.CurrentLocale : "en";
        public bool IsPopupOpen => _popupOverlayRoot != null && _popupOverlayRoot.activeSelf;

        private void Awake()
        {
            _cts = new CancellationTokenSource();
            InitializeServices();
            WireButtonJuice();
            WireControls();
            SyncInitialUiState();
            RefreshLocalizedTexts();
            ApplyTabSelection(0, false);
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                _androidBackHandler.HandleBack();
            }
        }

        private void OnDestroy()
        {
            _toastCts?.Cancel();
            _toastCts?.Dispose();
            _cts?.Cancel();
            _cts?.Dispose();
            _tabIndicatorTween.Stop();
            _coinRollTween.Stop();
            _gemRollTween.Stop();
            _progressTween.Stop();
            _toastTween.Stop();
            _activePopupBackToken?.Dispose();
            _activePopupTcs?.TrySetCanceled();

            if (_localizationService != null)
            {
                _localizationService.LocaleChanged -= RefreshLocalizedTexts;
            }

            _audioService?.Dispose();
            _saveService?.Dispose();
            _messageBus?.Dispose();
        }

        public void SelectTab(int index)
        {
            if (_tabPanels == null || index < 0 || index >= _tabPanels.Length)
            {
                return;
            }

            ApplyTabSelection(index, true);
        }

        public void TriggerPlayReward()
        {
            _currentLevel++;
            _progressValue = _progressValue >= 0.99f ? 0.25f : Mathf.Clamp01(_progressValue + 0.25f);
            AnimateProgressBar(_progressValue);
            UpdateLevelLabels();

            long beforeCoins = _economyService.GetBalance(CoinId);
            _economyService.Grant(CoinId, PlayRewardCoins, "demo_play_reward");
            long afterCoins = _economyService.GetBalance(CoinId);

            _hapticService.Play(HapticType.Success);
            SpawnFlyingTokens(_playButtonRect, _coinPill, CasualPalette.SunnyGold, FlyTokenCount, () =>
            {
                PunchRect(_coinPill);
                RollCoinDisplay(beforeCoins, afterCoins);
            });
            ShowToast($"+{PlayRewardCoins} Coins  |  {FormatLevelText(_currentLevel)}");
        }

        public void TriggerProgressBoost()
        {
            _progressValue = _progressValue >= 0.99f ? 0.25f : Mathf.Clamp01(_progressValue + 0.25f);
            AnimateProgressBar(_progressValue);
            _hapticService.Play(HapticType.Light);
            ShowToast($"Progress {Mathf.RoundToInt(_progressValue * 100f)}%");
        }

        public void TriggerPopupQueueDemo()
        {
            _popupQueue.Enqueue("special_deal", ct => ShowPopupAsync(
                "Special Deal",
                "Limited-time starter bundle: 2x Coins + 50 Gems for your next puzzle streak!",
                _localizationService.Get("claim"),
                CasualPalette.CoralAccent,
                () =>
                {
                    long before = _economyService.GetBalance(CoinId);
                    _economyService.Grant(CoinId, 200, "popup_special_deal");
                    RollCoinDisplay(before, _economyService.GetBalance(CoinId));
                    PunchRect(_coinPill);
                },
                ct));

            _popupQueue.Enqueue("daily_reward", ct => ShowPopupAsync(
                _localizationService.Get("daily_reward"),
                "Day 1 Check-in Bonus ready! Claim +100 Coins and keep your daily streak alive.",
                _localizationService.Get("claim"),
                CasualPalette.SunnyGold,
                () =>
                {
                    long before = _economyService.GetBalance(CoinId);
                    _economyService.Grant(CoinId, 100, "popup_daily_reward");
                    RollCoinDisplay(before, _economyService.GetBalance(CoinId));
                    PunchRect(_coinPill);
                },
                ct));

            _popupQueue.Enqueue("notice", ct => ShowPopupAsync(
                "Event Notice",
                "All 3 priority popups were processed cleanly one-at-a-time by HomePopupQueue!",
                "OK",
                CasualPalette.AmethystGem,
                null,
                ct));

            _popupQueue.ProcessAllAsync(_cts.Token).Forget();
        }

        public void TriggerErrorShake()
        {
            if (_errorShakeCardRect != null)
            {
                UIGameFeelPlayer.PlayErrorShake(_errorShakeCardRect, _runtimePreset);
            }

            _hapticService.Play(HapticType.Error);
            ShowToast(_localizationService.Get("insufficient_funds"));
        }

        public void TriggerExchangeGemToCoin()
        {
            long beforeGems = _economyService.GetBalance(GemId);
            if (!_economyService.TrySpend(new Cost(GemId, ExchangeGemCost), "demo_gem_exchange"))
            {
                if (_exchangeCardRect != null)
                {
                    UIGameFeelPlayer.PlayErrorShake(_exchangeCardRect, _runtimePreset);
                }

                _hapticService.Play(HapticType.Error);
                ShowToast(_localizationService.Get("insufficient_funds"));
                return;
            }

            long beforeCoins = _economyService.GetBalance(CoinId);
            _economyService.Grant(CoinId, ExchangeCoinGrant, "demo_gem_exchange");

            RollGemDisplay(beforeGems, _economyService.GetBalance(GemId));
            PunchRect(_gemPill);
            _hapticService.Play(HapticType.Success);

            SpawnFlyingTokens(_exchangeCardRect, _coinPill, CasualPalette.SunnyGold, FlyTokenCount, () =>
            {
                PunchRect(_coinPill);
                RollCoinDisplay(beforeCoins, _economyService.GetBalance(CoinId));
            });
            ShowToast($"+{ExchangeCoinGrant} Coins!");
        }

        public void TriggerPurchaseGems()
        {
            PurchaseGemsAsync(_cts.Token).Forget();
        }

        public void TriggerPurchaseRemoveAds()
        {
            PurchaseRemoveAdsAsync(_cts.Token).Forget();
        }

        public void TriggerRestorePurchases()
        {
            RestorePurchasesAsync(_cts.Token).Forget();
        }

        public void CycleLanguage()
        {
            string nextLocale = string.Equals(_localizationService.CurrentLocale, "en", StringComparison.OrdinalIgnoreCase)
                ? "vi"
                : "en";
            _localizationService.SetLocale(nextLocale);
            _hapticService.Play(HapticType.Light);
            ShowToast($"{_localizationService.Get("language")}: {nextLocale.ToUpperInvariant()}");
        }

        public void DismissActivePopup()
        {
            _activePopupTcs?.TrySetResult(false);
        }

        private void InitializeServices()
        {
            _runtimePreset = _gameFeelPreset != null ? _gameFeelPreset : ScriptableObject.CreateInstance<UIGameFeelPreset>();
            SaveConfig saveConfig = _saveConfig != null ? _saveConfig : ScriptableObject.CreateInstance<SaveConfig>();
            CurrencyConfig currencyConfig = _currencyConfig != null ? _currencyConfig : ScriptableObject.CreateInstance<CurrencyConfig>();
            ShopConfig shopConfig = _shopConfig != null ? _shopConfig : ScriptableObject.CreateInstance<ShopConfig>();
            AudioConfig audioConfig = _audioConfig != null ? _audioConfig : ScriptableObject.CreateInstance<AudioConfig>();
            LocalizationConfig localizationConfig = _localizationConfig != null ? _localizationConfig : ScriptableObject.CreateInstance<LocalizationConfig>();
            IapConfig runtimeIapConfig = BuildRuntimeIapConfig(_iapConfig);

            _messageBus = new MessageBus();
            _analyticsService = new AnalyticsService();

            string saveDir = Path.Combine(Application.persistentDataPath, "UIGameFeelDemo");
            _saveService = new JsonSaveService(saveDir, saveConfig, null, _messageBus);
            _inventoryService = new InventoryService(_saveService, null, _analyticsService);
            _economyService = new EconomyService(
                _saveService,
                currencyConfig,
                shopConfig,
                _inventoryService,
                null,
                _analyticsService,
                _messageBus);

            if (_economyService.GetBalance(CoinId) == 0 && _economyService.GetBalance(GemId) == 0)
            {
                _economyService.SetBalance(CoinId, InitialCoins, "demo_seed");
                _economyService.SetBalance(GemId, InitialGems, "demo_seed");
            }

            _audioService = new AudioService(_saveService, audioConfig, _messageBus, _musicSource, _sfxSource);
            _hapticService = new HapticService(_saveService);
            _localizationService = new CsvLocalizationService(localizationConfig, _saveService);
            _localizationService.LocaleChanged += RefreshLocalizedTexts;

            var processor = new PurchaseProcessor(
                runtimeIapConfig,
                new NoOpReceiptValidator(),
                _saveService,
                _economyService,
                _inventoryService,
                _messageBus,
                _analyticsService);

            _iapService = new FakeIapService(runtimeIapConfig, processor);
            _iapService.SimulatedRestoredIds.Add(RemoveAdsProductId);
            _iapService.InitializeAsync(_cts.Token).Forget();

            _consentService = new FakeConsentService { RequiresPrivacyOptions = true };
            _popupQueue = new HomePopupQueue(_popupPriorityConfig);
            _androidBackHandler = new AndroidBackHandler();
            _androidBackHandler.SetHomeExitHandler(ShowExitConfirmPopup);

#if PUZZLEKIT_DEBUG || DEBUG
            if (_debugOverlay != null)
            {
                _debugOverlay.AnalyticsService = _analyticsService;
                _debugOverlay.OnGrantCurrency = (currencyId, amount) =>
                {
                    long before = _economyService.GetBalance(currencyId);
                    _economyService.Grant(currencyId, amount, "debug_overlay");
                    long after = _economyService.GetBalance(currencyId);
                    if (currencyId == CoinId)
                    {
                        RollCoinDisplay(before, after);
                    }
                    else if (currencyId == GemId)
                    {
                        RollGemDisplay(before, after);
                    }
                };
                _debugOverlay.OnJumpToLevel = level =>
                {
                    _currentLevel = Mathf.Max(1, level);
                    UpdateLevelLabels();
                };
                _debugOverlay.OnWipeSave = () =>
                {
                    _saveService.WipeAll();
                    _economyService.SetBalance(CoinId, InitialCoins, "demo_reset");
                    _economyService.SetBalance(GemId, InitialGems, "demo_reset");
                    SyncCurrencyTextsImmediate();
                };
            }
#endif
        }

        private static IapConfig BuildRuntimeIapConfig(IapConfig source)
        {
            IapConfig runtimeConfig = source != null
                ? Instantiate(source)
                : ScriptableObject.CreateInstance<IapConfig>();

            if (runtimeConfig.FindProduct(GemPackProductId) == null)
            {
                runtimeConfig.products.Add(new IapProductDefinition
                {
                    productId = GemPackProductId,
                    isConsumable = true,
                    isRemoveAds = false,
                    fallbackLocalizedPrice = "$1.99",
                    grants = new List<RewardGrant> { new RewardGrant(GemId, 100, true) }
                });
            }

            if (runtimeConfig.FindProduct(RemoveAdsProductId) == null)
            {
                runtimeConfig.products.Add(new IapProductDefinition
                {
                    productId = RemoveAdsProductId,
                    isConsumable = false,
                    isRemoveAds = true,
                    fallbackLocalizedPrice = "$4.99",
                    grants = new List<RewardGrant>()
                });
            }

            return runtimeConfig;
        }

        private void WireButtonJuice()
        {
            UIButtonJuice[] buttons = FindObjectsByType<UIButtonJuice>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            AudioClip defaultClick = _audioConfig != null ? _audioConfig.DefaultButtonClickClip : null;
            for (int i = 0; i < buttons.Length; i++)
            {
                buttons[i].Configure(_runtimePreset, defaultClick);
                buttons[i].OnPlayClickSound = clip =>
                {
                    AudioClip toPlay = clip != null ? clip : defaultClick;
                    _audioService.PlaySfx(toPlay);
                    _hapticService.Play(HapticType.Light);
                };
            }
        }

        private void WireControls()
        {
            if (_addCoinButton != null)
            {
                _addCoinButton.onClick.AddListener(() => SelectTab(1));
            }

            if (_addGemButton != null)
            {
                _addGemButton.onClick.AddListener(() => SelectTab(1));
            }

            if (_tabButtons != null)
            {
                for (int i = 0; i < _tabButtons.Length; i++)
                {
                    int tabIndex = i;
                    if (_tabButtons[i] != null)
                    {
                        _tabButtons[i].onClick.AddListener(() => SelectTab(tabIndex));
                    }
                }
            }

            if (_progressBoostButton != null)
            {
                _progressBoostButton.onClick.AddListener(TriggerProgressBoost);
            }

            if (_playButton != null)
            {
                _playButton.onClick.AddListener(TriggerPlayReward);
            }

            if (_dailyRewardCardButton != null)
            {
                _dailyRewardCardButton.onClick.AddListener(() => ShowSinglePopup(
                    _localizationService.Get("daily_reward"),
                    "Daily Check-in! Claim +100 Coins right now.",
                    _localizationService.Get("claim"),
                    CasualPalette.SunnyGold,
                    () =>
                    {
                        long before = _economyService.GetBalance(CoinId);
                        _economyService.Grant(CoinId, 100, "daily_checkin");
                        RollCoinDisplay(before, _economyService.GetBalance(CoinId));
                        PunchRect(_coinPill);
                    }));
            }

            if (_specialDealCardButton != null)
            {
                _specialDealCardButton.onClick.AddListener(() => ShowSinglePopup(
                    "Special Deal",
                    "Flash Offer: +50 Gems & +250 Coins bonus bundle!",
                    _localizationService.Get("claim"),
                    CasualPalette.CoralAccent,
                    () =>
                    {
                        long beforeCoins = _economyService.GetBalance(CoinId);
                        long beforeGems = _economyService.GetBalance(GemId);
                        _economyService.Grant(CoinId, 250, "special_deal");
                        _economyService.Grant(GemId, 50, "special_deal");
                        RollCoinDisplay(beforeCoins, _economyService.GetBalance(CoinId));
                        RollGemDisplay(beforeGems, _economyService.GetBalance(GemId));
                        PunchRect(_coinPill);
                        PunchRect(_gemPill);
                    }));
            }

            if (_popupQueueCardButton != null)
            {
                _popupQueueCardButton.onClick.AddListener(TriggerPopupQueueDemo);
            }

            if (_errorShakeCardButton != null)
            {
                _errorShakeCardButton.onClick.AddListener(TriggerErrorShake);
            }

            if (_exchangeGemToCoinButton != null)
            {
                _exchangeGemToCoinButton.onClick.AddListener(TriggerExchangeGemToCoin);
            }

            if (_buyGemsButton != null)
            {
                _buyGemsButton.onClick.AddListener(TriggerPurchaseGems);
            }

            if (_removeAdsButton != null)
            {
                _removeAdsButton.onClick.AddListener(TriggerPurchaseRemoveAds);
            }

            if (_restorePurchasesButton != null)
            {
                _restorePurchasesButton.onClick.AddListener(TriggerRestorePurchases);
            }

            if (_musicToggle != null)
            {
                _musicToggle.onValueChanged.AddListener(isOn =>
                {
                    _audioService.MusicMuted = !isOn;
                    ShowToast($"{_localizationService.Get("music")}: {(isOn ? "ON" : "OFF")}");
                });
            }

            if (_musicSlider != null)
            {
                _musicSlider.onValueChanged.AddListener(value => _audioService.MusicVolume = value);
            }

            if (_sfxToggle != null)
            {
                _sfxToggle.onValueChanged.AddListener(isOn =>
                {
                    _audioService.SfxMuted = !isOn;
                    ShowToast($"{_localizationService.Get("sfx")}: {(isOn ? "ON" : "OFF")}");
                });
            }

            if (_sfxSlider != null)
            {
                _sfxSlider.onValueChanged.AddListener(value => _audioService.SfxVolume = value);
            }

            if (_hapticsToggle != null)
            {
                _hapticsToggle.onValueChanged.AddListener(isOn =>
                {
                    _hapticService.Enabled = isOn;
                    ShowToast($"{_localizationService.Get("haptics")}: {(isOn ? "ON" : "OFF")}");
                });
            }

            if (_languageButton != null)
            {
                _languageButton.onClick.AddListener(CycleLanguage);
            }

            if (_privacyButton != null)
            {
                _privacyButton.onClick.AddListener(() => ShowPrivacyOptionsAsync(_cts.Token).Forget());
            }

            if (_popupPrimaryButton != null)
            {
                _popupPrimaryButton.onClick.AddListener(() => _activePopupTcs?.TrySetResult(true));
            }

            if (_popupCloseButton != null)
            {
                _popupCloseButton.onClick.AddListener(() => _activePopupTcs?.TrySetResult(false));
            }
        }

        private void SyncInitialUiState()
        {
            SyncCurrencyTextsImmediate();
            UpdateLevelLabels();

            if (_progressFillImage != null)
            {
                _progressFillImage.fillAmount = _progressValue;
            }

            if (_progressPercentText != null)
            {
                _progressPercentText.text = $"{Mathf.RoundToInt(_progressValue * 100f)}%";
            }

            if (_musicToggle != null)
            {
                _musicToggle.SetIsOnWithoutNotify(!_audioService.MusicMuted);
            }

            if (_musicSlider != null)
            {
                _musicSlider.SetValueWithoutNotify(_audioService.MusicVolume);
            }

            if (_sfxToggle != null)
            {
                _sfxToggle.SetIsOnWithoutNotify(!_audioService.SfxMuted);
            }

            if (_sfxSlider != null)
            {
                _sfxSlider.SetValueWithoutNotify(_audioService.SfxVolume);
            }

            if (_hapticsToggle != null)
            {
                _hapticsToggle.SetIsOnWithoutNotify(_hapticService.Enabled);
            }

            if (_toastCanvasGroup != null)
            {
                _toastCanvasGroup.alpha = 0f;
            }

            if (_popupOverlayRoot != null)
            {
                _popupOverlayRoot.SetActive(false);
            }
        }

        private void SyncCurrencyTextsImmediate()
        {
            _displayedCoins = _economyService.GetBalance(CoinId);
            _displayedGems = _economyService.GetBalance(GemId);

            if (_coinText != null)
            {
                _coinText.text = _displayedCoins.ToString("N0");
            }

            if (_gemText != null)
            {
                _gemText.text = _displayedGems.ToString("N0");
            }
        }

        private void UpdateLevelLabels()
        {
            string formatted = FormatLevelText(_currentLevel);
            if (_levelText != null)
            {
                _levelText.text = $"LVL {_currentLevel}";
            }

            if (_heroLevelBadgeText != null)
            {
                _heroLevelBadgeText.text = formatted.ToUpperInvariant();
            }
        }

        private string FormatLevelText(int level)
        {
            return _localizationService != null
                ? _localizationService.Get("level_n", level)
                : $"Level {level}";
        }

        private void RefreshLocalizedTexts()
        {
            if (_localizationService == null)
            {
                return;
            }

            UpdateLevelLabels();

            if (_tabButtonLabels != null)
            {
                if (_tabButtonLabels.Length > 0 && _tabButtonLabels[0] != null)
                {
                    _tabButtonLabels[0].text = _localizationService.Get("home");
                }

                if (_tabButtonLabels.Length > 1 && _tabButtonLabels[1] != null)
                {
                    _tabButtonLabels[1].text = _localizationService.Get("shop");
                }

                if (_tabButtonLabels.Length > 2 && _tabButtonLabels[2] != null)
                {
                    _tabButtonLabels[2].text = _localizationService.Get("settings");
                }
            }

            if (_playButtonLabel != null)
            {
                _playButtonLabel.text = _localizationService.Get("play").ToUpperInvariant();
            }

            if (_dailyRewardCardLabel != null)
            {
                _dailyRewardCardLabel.text = _localizationService.Get("daily_reward");
            }

            if (_shopHeaderText != null)
            {
                _shopHeaderText.text = _localizationService.Get("shop").ToUpperInvariant();
            }

            if (_removeAdsTitleText != null)
            {
                _removeAdsTitleText.text = _localizationService.Get("remove_ads");
            }

            if (_removeAdsPriceText != null && _iapService != null && _iapService.HasEntitlement(RemoveAdsProductId))
            {
                _removeAdsPriceText.text = _localizationService.Get("claimed").ToUpperInvariant();
            }

            if (_restorePurchasesLabel != null)
            {
                _restorePurchasesLabel.text = _localizationService.Get("restore_purchases");
            }

            if (_settingsHeaderText != null)
            {
                _settingsHeaderText.text = _localizationService.Get("settings").ToUpperInvariant();
            }

            if (_musicLabel != null)
            {
                _musicLabel.text = _localizationService.Get("music");
            }

            if (_sfxLabel != null)
            {
                _sfxLabel.text = _localizationService.Get("sfx");
            }

            if (_hapticsLabel != null)
            {
                _hapticsLabel.text = _localizationService.Get("haptics");
            }

            if (_languageLabel != null)
            {
                _languageLabel.text = _localizationService.Get("language");
            }

            if (_languageValueText != null)
            {
                _languageValueText.text = $"< {_localizationService.CurrentLocale.ToUpperInvariant()} >";
            }

            if (_privacyButtonLabel != null)
            {
                _privacyButtonLabel.text = _localizationService.Get("privacy_options");
            }
        }

        private void ApplyTabSelection(int index, bool animate)
        {
            _activeTabIndex = index;

            for (int i = 0; i < _tabPanels.Length; i++)
            {
                bool active = i == index;
                if (_tabPanels[i] != null)
                {
                    _tabPanels[i].SetActive(active);
                }

                if (_tabButtonLabels != null && i < _tabButtonLabels.Length && _tabButtonLabels[i] != null)
                {
                    _tabButtonLabels[i].color = active ? CasualPalette.DarkInkText : CasualPalette.WhiteText;
                }
            }

            if (_tabIndicator != null && _tabButtons != null && index < _tabButtons.Length && _tabButtons[index] != null)
            {
                RectTransform targetRect = (RectTransform)_tabButtons[index].transform;
                float targetX = targetRect.anchoredPosition.x;
                _tabIndicatorTween.Stop();
                if (animate)
                {
                    _tabIndicatorTween = Tween.UIAnchoredPositionX(
                        _tabIndicator,
                        targetX,
                        _runtimePreset.TabSpringDuration,
                        Ease.OutBack,
                        useUnscaledTime: true);
                }
                else
                {
                    Vector2 pos = _tabIndicator.anchoredPosition;
                    pos.x = targetX;
                    _tabIndicator.anchoredPosition = pos;
                }
            }

            if (animate && _tabPanels[index] != null)
            {
                Transform panelTransform = _tabPanels[index].transform;
                panelTransform.localScale = Vector3.one * 0.96f;
                UIGameFeelPlayer.PlayTabSpring(panelTransform, Vector3.one, _runtimePreset);

                if (_tabCanvasGroups != null && index < _tabCanvasGroups.Length && _tabCanvasGroups[index] != null)
                {
                    _tabCanvasGroups[index].alpha = 0f;
                    Tween.Alpha(_tabCanvasGroups[index], 1f, _runtimePreset.TabSpringDuration * 0.8f, Ease.OutQuad, useUnscaledTime: true);
                }
            }
        }

        private void AnimateProgressBar(float targetFill)
        {
            if (_progressFillImage == null)
            {
                return;
            }

            _progressTween.Stop();
            _progressTween = UIGameFeelPlayer.PlayProgressFill(_progressFillImage, targetFill, _runtimePreset);

            if (_progressPercentText != null)
            {
                _progressPercentText.text = $"{Mathf.RoundToInt(targetFill * 100f)}%";
            }
        }

        private void RollCoinDisplay(long fromValue, long toValue)
        {
            _displayedCoins = toValue;
            if (_coinText == null)
            {
                return;
            }

            _coinRollTween.Stop();
            _coinRollTween = UIGameFeelPlayer.PlayCounterRoll(
                fromValue,
                toValue,
                _runtimePreset,
                val =>
                {
                    if (_coinText != null)
                    {
                        _coinText.text = val.ToString("N0");
                    }
                });
        }

        private void RollGemDisplay(long fromValue, long toValue)
        {
            _displayedGems = toValue;
            if (_gemText == null)
            {
                return;
            }

            _gemRollTween.Stop();
            _gemRollTween = UIGameFeelPlayer.PlayCounterRoll(
                fromValue,
                toValue,
                _runtimePreset,
                val =>
                {
                    if (_gemText != null)
                    {
                        _gemText.text = val.ToString("N0");
                    }
                });
        }

        private void PunchRect(RectTransform target)
        {
            if (target != null)
            {
                UIGameFeelPlayer.PlayButtonPunch(target, _runtimePreset);
            }
        }

        private void SpawnFlyingTokens(
            RectTransform sourceRect,
            RectTransform targetRect,
            Color tokenColor,
            int count,
            Action onArrived)
        {
            if (_flyFxContainer == null || sourceRect == null || targetRect == null)
            {
                onArrived?.Invoke();
                return;
            }

            Vector2 startLocal = WorldToLocalInContainer(sourceRect.position);
            Vector2 endLocal = WorldToLocalInContainer(targetRect.position);
            bool notified = false;

            for (int i = 0; i < count; i++)
            {
                int index = i;
                var tokenGo = new GameObject($"FlyToken_{i}", typeof(RectTransform), typeof(UnityEngine.UI.Image));
                tokenGo.transform.SetParent(_flyFxContainer, false);

                RectTransform rt = (RectTransform)tokenGo.transform;
                rt.sizeDelta = new Vector2(44f, 44f);
                rt.anchoredPosition = startLocal;

                UnityEngine.UI.Image img = tokenGo.GetComponent<UnityEngine.UI.Image>();
                img.sprite = _roundedPillSprite;
                img.color = tokenColor;
                img.raycastTarget = false;

                float spreadX = (index - (count - 1) * 0.5f) * 58f;
                float spreadY = (index % 2 == 0 ? 1f : -1f) * 42f;
                Vector2 controlPoint = (startLocal + endLocal) * 0.5f + new Vector2(spreadX, 160f + spreadY);
                float delay = index * 0.045f;
                float duration = _runtimePreset.CoinFlyDuration;

                Tween.Custom(
                    0f,
                    1f,
                    duration,
                    t =>
                    {
                        if (rt == null)
                        {
                            return;
                        }

                        float inv = 1f - t;
                        rt.anchoredPosition = (inv * inv * startLocal) + (2f * inv * t * controlPoint) + (t * t * endLocal);
                        float scale = Mathf.Lerp(1.15f, 0.72f, t);
                        rt.localScale = new Vector3(scale, scale, 1f);
                    },
                    Ease.InOutQuad,
                    startDelay: delay,
                    useUnscaledTime: true).OnComplete(() =>
                {
                    if (!notified)
                    {
                        notified = true;
                        onArrived?.Invoke();
                    }

                    if (tokenGo != null)
                    {
                        Destroy(tokenGo);
                    }
                });
            }
        }

        private Vector2 WorldToLocalInContainer(Vector3 worldPos)
        {
            Vector3 local = _flyFxContainer.InverseTransformPoint(worldPos);
            return new Vector2(local.x, local.y);
        }

        private async UniTaskVoid PurchaseGemsAsync(CancellationToken ct)
        {
            long beforeGems = _economyService.GetBalance(GemId);
            PurchaseResult result = await _iapService.PurchaseAsync(GemPackProductId, ct);
            if (result.Status == PurchaseStatus.Succeeded)
            {
                long afterGems = _economyService.GetBalance(GemId);
                _hapticService.Play(HapticType.Success);
                SpawnFlyingTokens(_buyGemsCardRect, _gemPill, CasualPalette.AmethystGem, FlyTokenCount, () =>
                {
                    PunchRect(_gemPill);
                    RollGemDisplay(beforeGems, afterGems);
                });
                ShowToast("+100 Gems Purchased!");
            }
            else
            {
                ShowToast($"Purchase failed: {result.Status}");
            }
        }

        private async UniTaskVoid PurchaseRemoveAdsAsync(CancellationToken ct)
        {
            if (_iapService.HasEntitlement(RemoveAdsProductId))
            {
                ShowToast(_localizationService.Get("claimed"));
                return;
            }

            PurchaseResult result = await _iapService.PurchaseAsync(RemoveAdsProductId, ct);
            if (result.Status == PurchaseStatus.Succeeded || result.Status == PurchaseStatus.AlreadyOwned)
            {
                _hapticService.Play(HapticType.Success);
                if (_removeAdsPriceText != null)
                {
                    _removeAdsPriceText.text = _localizationService.Get("claimed").ToUpperInvariant();
                }

                ShowToast($"{_localizationService.Get("remove_ads")}: {_localizationService.Get("claimed")}!");
            }
            else
            {
                ShowToast($"Purchase failed: {result.Status}");
            }
        }

        private async UniTaskVoid RestorePurchasesAsync(CancellationToken ct)
        {
            RestoreResult result = await _iapService.RestorePurchasesAsync(ct);
            if (result.Succeeded)
            {
                _hapticService.Play(HapticType.Success);
                RefreshLocalizedTexts();
                ShowToast($"{_localizationService.Get("restore_purchases")}: {result.RestoredProductIds.Count} item(s)");
            }
        }

        private async UniTaskVoid ShowPrivacyOptionsAsync(CancellationToken ct)
        {
            await _consentService.ShowPrivacyOptionsAsync(ct);
            _hapticService.Play(HapticType.Light);
            ShowToast($"{_localizationService.Get("privacy_options")}: {_consentService.Status}");
        }

        private void ShowSinglePopup(string title, string body, string primaryLabel, Color headerColor, Action onClaim)
        {
            if (_isPopupAnimating || IsPopupOpen)
            {
                return;
            }

            ShowPopupAsync(title, body, primaryLabel, headerColor, onClaim, _cts.Token).Forget();
        }

        private void ShowExitConfirmPopup()
        {
            ShowSinglePopup(
                "Exit Demo",
                _localizationService.Get("exit_confirm"),
                "OK",
                CasualPalette.CoralAccent,
                () => ShowToast("Back handled by AndroidBackHandler"));
        }

        private async UniTask ShowPopupAsync(
            string title,
            string body,
            string primaryLabel,
            Color headerColor,
            Action onPrimary,
            CancellationToken ct)
        {
            if (_popupOverlayRoot == null || _popupCardRect == null)
            {
                return;
            }

            _isPopupAnimating = true;

            if (_popupHeaderRibbon != null)
            {
                _popupHeaderRibbon.color = headerColor;
            }

            if (_popupTitleText != null)
            {
                _popupTitleText.text = title;
            }

            if (_popupBodyText != null)
            {
                _popupBodyText.text = body;
            }

            if (_popupPrimaryLabel != null)
            {
                _popupPrimaryLabel.text = primaryLabel;
            }

            _popupOverlayRoot.SetActive(true);
            UIGameFeelPlayer.PlayPopupShow(_popupCardRect, _popupBackdropCanvasGroup, _runtimePreset);

            _activePopupTcs = new UniTaskCompletionSource<bool>();
            _activePopupBackToken?.Dispose();
            _activePopupBackToken = _androidBackHandler.PushPopup(DismissActivePopup);
            _isPopupAnimating = false;

            bool confirmed = false;
            try
            {
                confirmed = await _activePopupTcs.Task.AttachExternalCancellation(ct);
            }
            catch (OperationCanceledException)
            {
                _activePopupBackToken?.Dispose();
                _activePopupBackToken = null;
                _activePopupTcs = null;
                return;
            }

            _activePopupBackToken?.Dispose();
            _activePopupBackToken = null;
            _activePopupTcs = null;

            if (confirmed)
            {
                onPrimary?.Invoke();
                _hapticService.Play(HapticType.Success);
            }

            _isPopupAnimating = true;
            UIGameFeelPlayer.PlayPopupHide(_popupCardRect, _popupBackdropCanvasGroup, _runtimePreset);
            await UniTask.Delay(
                TimeSpan.FromSeconds(_runtimePreset.PopupHideDuration + 0.02f),
                DelayType.UnscaledDeltaTime,
                PlayerLoopTiming.Update,
                ct).SuppressCancellationThrow();

            if (_popupOverlayRoot != null)
            {
                _popupOverlayRoot.SetActive(false);
            }

            _isPopupAnimating = false;
        }

        private void ShowToast(string message)
        {
            if (_toastCanvasGroup == null || _toastText == null)
            {
                return;
            }

            _toastCts?.Cancel();
            _toastCts?.Dispose();
            _toastCts = CancellationTokenSource.CreateLinkedTokenSource(_cts.Token);
            RunToastAsync(message, _toastCts.Token).Forget();
        }

        private async UniTaskVoid RunToastAsync(string message, CancellationToken ct)
        {
            _toastText.text = message;
            _toastTween.Stop();
            _toastCanvasGroup.alpha = 0f;

            if (_toastRect != null)
            {
                _toastRect.localScale = Vector3.one * 0.92f;
                Tween.Scale(_toastRect, Vector3.one, 0.16f, Ease.OutBack, useUnscaledTime: true);
            }

            _toastTween = Tween.Alpha(_toastCanvasGroup, 1f, 0.14f, Ease.OutQuad, useUnscaledTime: true);

            bool canceled = await UniTask.Delay(
                TimeSpan.FromSeconds(1.8f),
                DelayType.UnscaledDeltaTime,
                PlayerLoopTiming.Update,
                ct).SuppressCancellationThrow();

            if (canceled || _toastCanvasGroup == null)
            {
                return;
            }

            _toastTween = Tween.Alpha(_toastCanvasGroup, 0f, 0.2f, Ease.InQuad, useUnscaledTime: true);
        }
    }
}
