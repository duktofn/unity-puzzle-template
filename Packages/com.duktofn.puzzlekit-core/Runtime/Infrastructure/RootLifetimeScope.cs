using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using VContainer;
using VContainer.Unity;

namespace PuzzleKit.Core
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class RootLifetimeScope : LifetimeScope
    {
        private static RootLifetimeScope _instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
        }

        [SerializeField] private BootConfig _bootConfig;
        [SerializeField] private SaveConfig _saveConfig;
        [SerializeField] private AudioConfig _audioConfig;
        [SerializeField] private LocalizationConfig _localizationConfig;
        [SerializeField] private LevelConfig _levelConfig;
        [SerializeField] private TimeConfig _timeConfig;
        [SerializeField] private CurrencyConfig _currencyConfig;
        [SerializeField] private ShopConfig _shopConfig;
        [SerializeField] private InventoryConfig _inventoryConfig;
        [SerializeField] private RewardConfig _rewardConfig;
        [SerializeField] private EventDealConfig _eventDealConfig;
        [SerializeField] private AdsConfig _adsConfig;
        [SerializeField] private IapConfig _iapConfig;
        [SerializeField] private string _remoteConfigUrl;

        protected override void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }

            _instance = this;
            DontDestroyOnLoad(gameObject);
            base.Awake();
        }

        protected override void OnDestroy()
        {
            if (_instance == this)
            {
                _instance = null;
            }

            base.OnDestroy();
        }

        protected override void Configure(IContainerBuilder builder)
        {
            ConfigureCoreServices(builder);
            ConfigureMonetizationServices(builder);
            ConfigureGameServices(builder);
        }

        protected virtual void ConfigureCoreServices(IContainerBuilder builder)
        {
            builder.Register<MessageBus>(Lifetime.Singleton).As<IMessageBus>();
            builder.Register<SceneNavigator>(Lifetime.Singleton).As<ISceneNavigator>();
            builder.Register<AndroidBackHandler>(Lifetime.Singleton);
            builder.Register(_ => new BackgroundRetryRunner(), Lifetime.Singleton);
            builder.Register<NoOpAuthService>(Lifetime.Singleton).As<IAuthService>();
            builder.Register<NoOpCloudSaveProvider>(Lifetime.Singleton).As<ICloudSaveProvider>();
            builder.Register<NoOpCrashReporter>(Lifetime.Singleton).As<ICrashReporter>();

            builder.Register(resolver =>
            {
                var service = new AnalyticsService();
                IReadOnlyList<IAnalyticsCollector> collectors = resolver.Resolve<IReadOnlyList<IAnalyticsCollector>>();
                for (int i = 0; i < collectors.Count; i++)
                {
                    service.RegisterCollector(collectors[i]);
                }

                return service;
            }, Lifetime.Singleton).As<IAnalyticsService>().AsSelf();

            builder.Register(_ => new RemoteConfigService(
                _remoteConfigUrl,
                Path.Combine(Application.persistentDataPath, "remote_config_cache.json")), Lifetime.Singleton)
                .As<IRemoteConfigService>();

            builder.Register<UnityWebRequestTimeProbe>(Lifetime.Singleton).As<ITimeHttpProbe>();
            builder.Register<UnityMonotonicClock>(Lifetime.Singleton).As<IMonotonicClock>();

            if (_bootConfig != null)
            {
                builder.RegisterInstance(_bootConfig);
            }

            if (_audioConfig != null)
            {
                builder.RegisterInstance(_audioConfig);
            }

            if (_saveConfig != null)
            {
                builder.RegisterInstance(_saveConfig);
                builder.Register(resolver => new JsonSaveService(
                    Application.persistentDataPath,
                    _saveConfig,
                    resolver.Resolve<IReadOnlyList<ISaveMigration>>(),
                    resolver.Resolve<IMessageBus>()), Lifetime.Singleton)
                    .As<ISaveService>();

                builder.Register(resolver => new AudioService(
                    resolver.Resolve<ISaveService>(),
                    _audioConfig,
                    resolver.Resolve<IMessageBus>()), Lifetime.Singleton)
                    .As<IAudioService>()
                    .AsSelf();

                builder.Register<HapticService>(Lifetime.Singleton).As<IHapticService>();
                builder.Register(resolver =>
                {
                    AdsManager adsManager = _adsConfig != null && _timeConfig != null
                        ? resolver.Resolve<AdsManager>()
                        : null;

                    Func<int> interstitialProvider = adsManager != null ? () => adsManager.SessionInterstitialCount : (Func<int>)null;
                    Func<int> rewardedProvider = adsManager != null ? () => adsManager.SessionRewardedCount : (Func<int>)null;

                    return new SessionTracker(
                        resolver.Resolve<IAnalyticsService>(),
                        resolver.Resolve<ISaveService>(),
                        interstitialCountProvider: interstitialProvider,
                        rewardedCountProvider: rewardedProvider);
                }, Lifetime.Singleton);

                builder.Register<SaveLoadBootTask>(Lifetime.Singleton).As<IBootTask>();
                builder.Register<SessionStartBootTask>(Lifetime.Singleton).As<IBootTask>();
            }

            if (_localizationConfig != null)
            {
                builder.RegisterInstance(_localizationConfig);
                builder.Register(resolver => new CsvLocalizationService(
                    _localizationConfig,
                    _saveConfig != null ? resolver.Resolve<ISaveService>() : null), Lifetime.Singleton)
                    .As<ILocalizationService>();
            }

            if (_timeConfig != null)
            {
                builder.RegisterInstance(_timeConfig);
                builder.Register<AuthoritativeTimeService>(Lifetime.Singleton).As<ITimeService>();
                builder.Register<TimeSyncBootTask>(Lifetime.Singleton).As<IBootTask>();
            }

            if (_levelConfig != null)
            {
                builder.RegisterInstance(_levelConfig);
                builder.Register<UnityWebRequestLevelHttpClient>(Lifetime.Singleton).As<ILevelHttpClient>();
                builder.Register(_ => new BuiltInLevelDataProvider(_levelConfig), Lifetime.Singleton);
                builder.Register(resolver => new RemoteLevelSyncService(
                    _levelConfig,
                    resolver.Resolve<ILevelHttpClient>()), Lifetime.Singleton);
                builder.Register(resolver => new CompositeLevelDataProvider(
                    resolver.Resolve<RemoteLevelSyncService>(),
                    resolver.Resolve<BuiltInLevelDataProvider>()), Lifetime.Singleton)
                    .As<ILevelDataProvider>();

                if (!string.IsNullOrWhiteSpace(_levelConfig.remoteManifestUrl))
                {
                    builder.Register<RemoteLevelSyncBootTask>(Lifetime.Singleton).As<IBootTask>();
                }
            }

            if (_inventoryConfig != null)
            {
                builder.RegisterInstance(_inventoryConfig);
                if (_saveConfig != null)
                {
                    builder.Register<InventoryService>(Lifetime.Singleton).As<IInventoryService>();
                }
            }

            if (_currencyConfig != null)
            {
                builder.RegisterInstance(_currencyConfig);
            }

            if (_shopConfig != null)
            {
                builder.RegisterInstance(_shopConfig);
            }

            if (_saveConfig != null && _currencyConfig != null)
            {
                builder.Register(resolver => new EconomyService(
                    resolver.Resolve<ISaveService>(),
                    _currencyConfig,
                    _shopConfig,
                    _inventoryConfig != null ? resolver.Resolve<IInventoryService>() : null,
                    resolver.Resolve<IRemoteConfigService>(),
                    resolver.Resolve<IAnalyticsService>(),
                    resolver.Resolve<IMessageBus>()), Lifetime.Singleton)
                    .As<IEconomyService>();
            }

            if (_rewardConfig != null)
            {
                builder.RegisterInstance(_rewardConfig);
                if (_saveConfig != null && _timeConfig != null && _currencyConfig != null && _inventoryConfig != null)
                {
                    builder.Register<RewardService>(Lifetime.Singleton).As<IRewardService>();
                }
            }

            if (_eventDealConfig != null)
            {
                builder.RegisterInstance(_eventDealConfig);
                if (_saveConfig != null && _timeConfig != null)
                {
                    builder.Register<EventDealService>(Lifetime.Singleton).As<IEventDealService>();
                }
            }

            if (_adsConfig != null)
            {
                builder.RegisterInstance(_adsConfig);
                if (_saveConfig != null && _timeConfig != null)
                {
                    builder.Register<AdsManager>(Lifetime.Singleton);
                }
            }

            if (_iapConfig != null)
            {
                builder.RegisterInstance(_iapConfig);
                if (HasPurchaseProcessorDependencies())
                {
                    builder.Register<PurchaseProcessor>(Lifetime.Singleton);
                }
            }

            if (!string.IsNullOrWhiteSpace(_remoteConfigUrl))
            {
                builder.Register<RemoteConfigBootTask>(Lifetime.Singleton).As<IBootTask>();
            }

            builder.Register<ConsentAndIapBootTask>(Lifetime.Singleton).As<IBootTask>();

            builder.Register(resolver => new BootRunner(
                resolver.Resolve<IReadOnlyList<IBootTask>>(),
                resolver.Resolve<ISceneNavigator>(),
                _bootConfig,
                _saveConfig != null ? resolver.Resolve<ISaveService>() : null,
                resolver.Resolve<BackgroundRetryRunner>()), Lifetime.Singleton);

            builder.RegisterBuildCallback(resolver =>
            {
                SaveLifecycleHook hook = GetComponent<SaveLifecycleHook>();
                if (hook == null)
                {
                    hook = gameObject.AddComponent<SaveLifecycleHook>();
                }

                ISaveService saveService = _saveConfig != null ? resolver.Resolve<ISaveService>() : null;
                SessionTracker sessionTracker = _saveConfig != null ? resolver.Resolve<SessionTracker>() : null;
                ITimeService timeService = _timeConfig != null ? resolver.Resolve<ITimeService>() : null;
                hook.Initialize(saveService, sessionTracker, timeService);
            });
        }

        protected virtual void ConfigureMonetizationServices(IContainerBuilder builder)
        {
            builder.Register<FakeAdService>(Lifetime.Singleton).As<IAdService>();
            builder.Register<FakeConsentService>(Lifetime.Singleton).As<IConsentService>();
            builder.Register<NoOpReceiptValidator>(Lifetime.Singleton).As<IReceiptValidator>();
            builder.Register(resolver => new FakeIapService(
                _iapConfig,
                HasPurchaseProcessorDependencies() ? resolver.Resolve<PurchaseProcessor>() : null), Lifetime.Singleton)
                .As<IIapService>();
            builder.Register<EditorConsoleAnalyticsCollector>(Lifetime.Singleton).As<IAnalyticsCollector>();
        }

        protected virtual void ConfigureGameServices(IContainerBuilder builder)
        {
        }

        private bool HasPurchaseProcessorDependencies()
        {
            return _iapConfig != null && _saveConfig != null && _currencyConfig != null && _inventoryConfig != null;
        }
    }
}
