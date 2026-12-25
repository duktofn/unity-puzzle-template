using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using PrimeTween;
using UnityEngine;

namespace PuzzleKit.Core
{
    public sealed class CurrencyScatterAnimation : MonoBehaviour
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

        [Header("Scatter")]
        [Min(0)] [SerializeField] private int _coinCount = 15;
        [Min(0f)] [SerializeField] private float _scatterRadius = 160f;
        [Min(0f)] [SerializeField] private float _scatterDuration = 0.4f;
        [SerializeField] private Ease _scatterEase = Ease.OutQuad;

        [Header("Disappear")]
        [Min(0f)] [SerializeField] private float _delayBeforeShrink = 0.6f;
        [Min(0f)] [SerializeField] private float _shrinkDuration = 0.25f;
        [Min(0f)] [SerializeField] private float _shrinkStaggerInterval = 0.02f;
        [SerializeField] private Ease _shrinkEase = Ease.InBack;

        [Header("Audio")]
        [SerializeField] private AudioClip _burstClip;

        private readonly Queue<RectTransform> _pool = new Queue<RectTransform>();
        private readonly HashSet<RectTransform> _activeCoins = new HashSet<RectTransform>();
        private CancellationTokenSource _playCts;
        private IAudioService _audioService;
        private bool _isInitialized;

        public event Action OnCoinDisappeared;
        public event Action OnAllCoinsDisappeared;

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

        public int CoinCount
        {
            get => _coinCount;
            set => _coinCount = Mathf.Max(0, value);
        }

        public void SetAudioService(IAudioService audioService)
        {
            _audioService = audioService;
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

        public void PlayFromScreenCenter()
        {
            Vector3 center = new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0f);
            PlayAsync(center, isScreenPos: true).Forget();
        }

        public void PlayFromTransform(Transform source)
        {
            if (source == null)
            {
                PlayFromScreenCenter();
                return;
            }

            PlayAsync(source.position, isScreenPos: false, sourceTransform: source).Forget();
        }

        public void Play(Vector3 startPos, bool isScreenPos = false)
        {
            PlayAsync(startPos, isScreenPos).Forget();
        }

        public async UniTask PlayAsync(
            Vector3 startPos,
            bool isScreenPos = false,
            Transform sourceTransform = null,
            CancellationToken externalCt = default)
        {
            if (!isActiveAndEnabled)
            {
                return;
            }

            EnsureInitialized();
            if (_container == null)
            {
                return;
            }

            int count = Mathf.Max(0, _coinCount);
            if (count == 0)
            {
                OnAllCoinsDisappeared?.Invoke();
                return;
            }

            using CancellationTokenSource linkedCts = CancellationTokenSource.CreateLinkedTokenSource(GetPlayToken(), externalCt);
            CancellationToken ct = linkedCts.Token;

            Vector2 startLocalPos = CurrencyFxOverlay.WorldOrScreenToLocal(this, _container, startPos, isScreenPos, sourceTransform);
            List<RectTransform> batch = new List<RectTransform>(count);
            Vector2 effectiveSize = CurrencyFxOverlay.GetEffectiveSize(_coinSize, _coinSprite);
            int maxPoolSize = Mathf.Max(count * 2, 32);

            try
            {
                if (_burstClip != null && _audioService != null)
                {
                    _audioService.PlaySfx(_burstClip);
                }

                for (int i = 0; i < count; i++)
                {
                    ct.ThrowIfCancellationRequested();

                    RectTransform coin = CurrencyFxOverlay.RentCoin(_pool, _container, transform, "CoinScatterFx", effectiveSize, _coinSprite, _coinTint);
                    coin.anchoredPosition = startLocalPos;
                    coin.localScale = Vector3.zero;
                    coin.gameObject.SetActive(true);
                    _activeCoins.Add(coin);
                    batch.Add(coin);

                    float angle = (i / (float)count) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.25f, 0.25f);
                    Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    float distance = UnityEngine.Random.Range(_scatterRadius * 0.5f, _scatterRadius);
                    Vector2 scatterTarget = startLocalPos + direction * distance;

                    _ = Tween.Scale(coin, Vector3.one, _scatterDuration * 0.5f, Ease.OutQuad, useUnscaledTime: true);
                    _ = Tween.UIAnchoredPosition(coin, scatterTarget, _scatterDuration, _scatterEase, useUnscaledTime: true);
                }

                await DelaySecondsAsync(_scatterDuration + _delayBeforeShrink, ct);

                List<UniTask> disappearTasks = new List<UniTask>(batch.Count);
                for (int i = 0; i < batch.Count; i++)
                {
                    ct.ThrowIfCancellationRequested();

                    RectTransform coin = batch[i];
                    if (coin == null || !coin.gameObject.activeSelf)
                    {
                        continue;
                    }

                    disappearTasks.Add(ShrinkAndReleaseAsync(coin, maxPoolSize, ct));

                    if (_shrinkStaggerInterval > 0f && i < batch.Count - 1)
                    {
                        await DelaySecondsAsync(_shrinkStaggerInterval, ct);
                    }
                }

                await UniTask.WhenAll(disappearTasks);

                if (!ct.IsCancellationRequested)
                {
                    OnAllCoinsDisappeared?.Invoke();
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

        private async UniTask ShrinkAndReleaseAsync(RectTransform coin, int maxPoolSize, CancellationToken ct)
        {
            try
            {
                Tween scaleTween = Tween.Scale(coin, Vector3.zero, _shrinkDuration, _shrinkEase, useUnscaledTime: true);
                using (ct.Register(() => scaleTween.Stop()))
                {
                    await scaleTween;
                }

                if (!ct.IsCancellationRequested)
                {
                    OnCoinDisappeared?.Invoke();
                }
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
                _pool.Enqueue(CurrencyFxOverlay.CreateCoinObject("CoinScatterFx", _container, transform, effectiveSize, _coinSprite, _coinTint));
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
    }
}
