using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using PrimeTween;
using UnityEngine;

namespace PuzzleKit.Core
{
    public sealed class CurrencyFlyAnimation : MonoBehaviour
    {
        [Header("Layering")]
        [SerializeField] private bool _alwaysOnTop = true;
        [SerializeField] private int _overlaySortingOrder = 32767;
        [SerializeField] private bool _finishWhenDisabled;

        [Header("Visual")]
        [SerializeField] private Sprite _coinSprite;
        [SerializeField] private Color _coinTint = Color.white;
        [SerializeField] private Vector2 _coinSize = new Vector2(48f, 48f);
        [SerializeField] private RectTransform _container;
        [SerializeField] private RectTransform _defaultTarget;

        [Header("Burst")]
        [Min(0)] [SerializeField] private int _coinCount = 12;
        [Min(0f)] [SerializeField] private float _burstRadius = 150f;
        [Min(0f)] [SerializeField] private float _burstDuration = 0.35f;
        [SerializeField] private Ease _burstEase = Ease.OutQuad;

        [Header("Fly")]
        [Min(0f)] [SerializeField] private float _startFlyDelay = 0.08f;
        [Min(0f)] [SerializeField] private float _flyDuration = 0.55f;
        [Min(0f)] [SerializeField] private float _staggerInterval = 0.03f;
        [SerializeField] private Ease _flyEase = Ease.InBack;
        [SerializeField] private bool _randomizeFlyOrder = true;
        [Min(0.1f)] [SerializeField] private float _speedMultiplier = 1.4f;

        [Header("Impact")]
        [Min(0f)] [SerializeField] private float _targetPunchScale = 0.14f;
        [Min(0f)] [SerializeField] private float _targetPunchDuration = 0.18f;

        [Header("Audio")]
        [SerializeField] private AudioClip _burstClip;
        [SerializeField] private AudioClip _tickClip;
        [SerializeField] private AudioClip _completeClip;
        [Min(0f)] [SerializeField] private float _coinPitchStep = 0.03f;
        [Min(1f)] [SerializeField] private float _maxCoinPitch = 1.45f;

        private readonly Queue<RectTransform> _pool = new Queue<RectTransform>();
        private readonly HashSet<RectTransform> _activeCoins = new HashSet<RectTransform>();
        private CancellationTokenSource _playCts;
        private IAudioService _audioService;
        private bool _isInitialized;

        public event Action OnCoinArrived;
        public event Action OnAllCoinsArrived;
        public event Action<float> OnCoinTickPitch;

        public int ActiveCoinCount => _activeCoins.Count;

        public Sprite CoinSprite
        {
            get => _coinSprite;
            set => _coinSprite = value;
        }

        public Color CoinTint
        {
            get => _coinTint;
            set => _coinTint = value;
        }

        public Vector2 CoinSize
        {
            get => _coinSize;
            set => _coinSize = value;
        }

        public RectTransform DefaultTarget
        {
            get => _defaultTarget;
            set => _defaultTarget = value;
        }

        public int CoinCount
        {
            get => _coinCount;
            set => _coinCount = Mathf.Max(0, value);
        }

        public void SetAudioService(IAudioService audioService)
        {
            _audioService = audioService;
        }

        public static RectTransform GetOrCreateOverlayContainer(int sortingOrder = 32767)
        {
            return CurrencyFxOverlay.GetOrCreateOverlayContainer(sortingOrder);
        }

        private void Awake()
        {
            EnsureInitialized();
            PrewarmPool();
        }

        private void OnEnable()
        {
            if (_playCts == null)
            {
                _playCts = new CancellationTokenSource();
            }
        }

        private void OnDisable()
        {
            if (!_finishWhenDisabled)
            {
                CancelAndReleaseAll();
            }
        }

        private void OnDestroy()
        {
            CancelAndReleaseAll();
        }

        public void PlayFromScreenCenter(RectTransform target = null)
        {
            Vector3 center = new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f);
            PlayAsync(center, target, isScreenPos: true).Forget();
        }

        public void PlayFromTransform(Transform source, RectTransform target = null)
        {
            if (source == null)
            {
                PlayFromScreenCenter(target);
                return;
            }

            PlayAsync(source.position, target, isScreenPos: false, sourceTransform: source).Forget();
        }

        public void Play(Vector3 startPos, RectTransform target = null, bool isScreenPos = false)
        {
            PlayAsync(startPos, target, isScreenPos).Forget();
        }

        public async UniTask PlayAsync(
            Vector3 startPos,
            RectTransform target = null,
            bool isScreenPos = false,
            Transform sourceTransform = null,
            CancellationToken externalCt = default)
        {
            if (!isActiveAndEnabled)
            {
                return;
            }

            EnsureInitialized();
            RectTransform targetTransform = target != null ? target : _defaultTarget;
            if (_container == null || targetTransform == null)
            {
                return;
            }

            int count = Mathf.Max(0, _coinCount);
            if (count == 0)
            {
                OnAllCoinsArrived?.Invoke();
                return;
            }

            using CancellationTokenSource linkedCts = CancellationTokenSource.CreateLinkedTokenSource(GetPlayToken(), externalCt);
            CancellationToken ct = linkedCts.Token;

            Vector2 startLocalPos = CurrencyFxOverlay.WorldOrScreenToLocal(this, _container, startPos, isScreenPos, sourceTransform);
            Vector2 targetLocalPos = CurrencyFxOverlay.WorldOrScreenToLocal(this, _container, targetTransform.position, false, targetTransform);

            float speed = Mathf.Max(0.1f, _speedMultiplier);
            float effectiveBurstDuration = _burstDuration / speed;
            float effectiveStartFlyDelay = _startFlyDelay / speed;
            float effectiveFlyDuration = _flyDuration / speed;
            float effectiveStaggerInterval = _staggerInterval / speed;

            List<RectTransform> batch = new List<RectTransform>(count);
            Vector2 effectiveSize = CurrencyFxOverlay.GetEffectiveSize(_coinSize, _coinSprite);
            int maxPoolSize = Mathf.Max(count * 2, 32);

            try
            {
                PlayClip(_burstClip);

                for (int i = 0; i < count; i++)
                {
                    ct.ThrowIfCancellationRequested();

                    RectTransform coin = CurrencyFxOverlay.RentCoin(_pool, _container, transform, "CoinFlyFx", effectiveSize, _coinSprite, _coinTint);
                    coin.anchoredPosition = startLocalPos;
                    coin.localScale = Vector3.zero;
                    coin.gameObject.SetActive(true);
                    _activeCoins.Add(coin);
                    batch.Add(coin);

                    float angle = (i / (float)count) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.25f, 0.25f);
                    Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    float distance = UnityEngine.Random.Range(_burstRadius * 0.5f, _burstRadius);
                    Vector2 burstTarget = startLocalPos + direction * distance;

                    _ = Tween.Scale(coin, Vector3.one, effectiveBurstDuration * 0.5f, Ease.OutQuad, useUnscaledTime: true);
                    _ = Tween.UIAnchoredPosition(coin, burstTarget, effectiveBurstDuration, _burstEase, useUnscaledTime: true);
                }

                await DelaySecondsAsync(effectiveBurstDuration + effectiveStartFlyDelay, ct);

                if (_randomizeFlyOrder && batch.Count > 1)
                {
                    Shuffle(batch);
                }

                List<UniTask> flyTasks = new List<UniTask>(batch.Count);
                int arrivedCount = 0;

                for (int i = 0; i < batch.Count; i++)
                {
                    ct.ThrowIfCancellationRequested();

                    RectTransform coin = batch[i];
                    if (coin == null || !coin.gameObject.activeSelf)
                    {
                        continue;
                    }

                    float coinFlyDuration = _randomizeFlyOrder
                        ? effectiveFlyDuration * UnityEngine.Random.Range(0.9f, 1.1f)
                        : effectiveFlyDuration;

                    int arrivalIndex = arrivedCount;
                    flyTasks.Add(FlySingleCoinAsync(coin, targetLocalPos, targetTransform, coinFlyDuration, () => arrivedCount++, maxPoolSize, ct));

                    if (effectiveStaggerInterval > 0f && i < batch.Count - 1)
                    {
                        await DelaySecondsAsync(effectiveStaggerInterval, ct);
                    }
                }

                await UniTask.WhenAll(flyTasks);

                if (!ct.IsCancellationRequested)
                {
                    PlayClip(_completeClip);
                    OnAllCoinsArrived?.Invoke();
                }
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                for (int i = 0; i < batch.Count; i++)
                {
                    CurrencyFxOverlay.ReleaseCoin(batch[i], _activeCoins, _pool, maxPoolSize);
                }
            }
        }

        private async UniTask FlySingleCoinAsync(
            RectTransform coin,
            Vector2 targetLocalPos,
            RectTransform targetTransform,
            float duration,
            Func<int> nextArrivalIndex,
            int maxPoolSize,
            CancellationToken ct)
        {
            try
            {
                Tween moveTween = Tween.UIAnchoredPosition(coin, targetLocalPos, duration, _flyEase, useUnscaledTime: true);
                using (ct.Register(() => moveTween.Stop()))
                {
                    await moveTween;
                }

                if (ct.IsCancellationRequested)
                {
                    return;
                }

                if (targetTransform != null && targetTransform.gameObject.activeInHierarchy && _targetPunchScale > 0f)
                {
                    _ = Tween.PunchScale(targetTransform, Vector3.one * _targetPunchScale, _targetPunchDuration, useUnscaledTime: true);
                }

                int index = nextArrivalIndex();
                float pitch = Mathf.Min(_maxCoinPitch, 1f + index * _coinPitchStep);
                OnCoinTickPitch?.Invoke(pitch);
                PlayClip(_tickClip);
                OnCoinArrived?.Invoke();
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                CurrencyFxOverlay.ReleaseCoin(coin, _activeCoins, _pool, maxPoolSize);
            }
        }

        private void EnsureInitialized()
        {
            if (_isInitialized && _container != null)
            {
                return;
            }

            _container = CurrencyFxOverlay.ResolveContainer(this, _alwaysOnTop, _overlaySortingOrder, _container);
            _isInitialized = true;
        }

        private void PrewarmPool()
        {
            int count = Mathf.Max(0, _coinCount);
            Vector2 effectiveSize = CurrencyFxOverlay.GetEffectiveSize(_coinSize, _coinSprite);
            for (int i = 0; i < count; i++)
            {
                _pool.Enqueue(CurrencyFxOverlay.CreateCoinObject("CoinFlyFx", _container, transform, effectiveSize, _coinSprite, _coinTint));
            }
        }

        private CancellationToken GetPlayToken()
        {
            if (_playCts == null)
            {
                _playCts = new CancellationTokenSource();
            }

            return _playCts.Token;
        }

        private void PlayClip(AudioClip clip)
        {
            if (clip != null && _audioService != null)
            {
                _audioService.PlaySfx(clip);
            }
        }

        private void CancelAndReleaseAll()
        {
            CancellationTokenSource cts = _playCts;
            _playCts = null;
            if (cts != null)
            {
                cts.Cancel();
                cts.Dispose();
            }

            if (_activeCoins.Count == 0)
            {
                return;
            }

            int maxPoolSize = Mathf.Max(_coinCount * 2, 32);
            RectTransform[] snapshot = new RectTransform[_activeCoins.Count];
            _activeCoins.CopyTo(snapshot);
            for (int i = 0; i < snapshot.Length; i++)
            {
                CurrencyFxOverlay.ReleaseCoin(snapshot[i], _activeCoins, _pool, maxPoolSize);
            }
        }

        private static async UniTask DelaySecondsAsync(float seconds, CancellationToken ct)
        {
            if (seconds <= 0f)
            {
                return;
            }

            await UniTask.Delay(Mathf.CeilToInt(seconds * 1000f), ignoreTimeScale: true, cancellationToken: ct);
        }

        private static void Shuffle<T>(List<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
