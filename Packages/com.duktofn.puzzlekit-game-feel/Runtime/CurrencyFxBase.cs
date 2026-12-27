using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using PrimeTween;
using PuzzleKit.Core;
using UnityEngine;

namespace PuzzleKit.GameFeel
{
    public abstract class CurrencyFxBase : MonoBehaviour
    {
        [Header("Layering")]
        [SerializeField] protected bool _alwaysOnTop = true;
        [SerializeField] protected int _overlaySortingOrder = 32767;
        [SerializeField] protected bool _finishWhenDisabled;

        [Header("Visual")]
        [SerializeField] protected Sprite _coinSprite;
        [SerializeField] protected Color _coinTint = Color.white;
        [SerializeField] protected Vector2 _coinSize = new Vector2(48f, 48f);
        [SerializeField] protected RectTransform _container;

        [Header("Burst")]
        [Min(0)] [SerializeField] protected int _coinCount = 12;

        [Header("Audio")]
        [SerializeField] protected AudioClip _burstClip;

        protected readonly Queue<RectTransform> _pool = new Queue<RectTransform>();
        protected readonly HashSet<RectTransform> _activeCoins = new HashSet<RectTransform>();
        private readonly Dictionary<RectTransform, int> _coinOwners = new Dictionary<RectTransform, int>();
        private int _nextPlayId;
        private CancellationTokenSource _playCts;
        private IAudioService _audioService;
        private bool _isInitialized;

        protected abstract string CoinObjectName { get; }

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
            DrainAndDestroyPool();
        }

        protected void EnsureInitialized()
        {
            if (_isInitialized && _container != null)
            {
                return;
            }

            _container = CurrencyFxOverlay.ResolveContainer(this, _alwaysOnTop, _overlaySortingOrder, _container);
            _isInitialized = true;
        }

        protected CancellationToken GetPlayToken()
        {
            if (_playCts == null)
            {
                _playCts = new CancellationTokenSource();
            }

            return _playCts.Token;
        }

        protected void PlayClip(AudioClip clip)
        {
            if (clip != null && _audioService != null)
            {
                _audioService.PlaySfx(clip);
            }
        }

        protected int GetMaxPoolSize(int count)
        {
            return Mathf.Max(count * 2, 32);
        }

        protected int AllocatePlayId() => ++_nextPlayId;

        protected void SpawnBurst(
            List<RectTransform> batch,
            int playId,
            Vector2 startLocalPos,
            int count,
            float radius,
            float duration,
            Ease ease,
            CancellationToken ct)
        {
            Vector2 effectiveSize = CurrencyFxOverlay.GetEffectiveSize(_coinSize, _coinSprite);
            ct.ThrowIfCancellationRequested();
            PlayClip(_burstClip);

            for (int i = 0; i < count; i++)
            {
                ct.ThrowIfCancellationRequested();

                RectTransform coin = CurrencyFxOverlay.RentCoin(_pool, _container, transform, CoinObjectName, effectiveSize, _coinSprite, _coinTint);
                coin.anchoredPosition = startLocalPos;
                coin.localScale = duration > 0f ? Vector3.zero : Vector3.one;
                coin.gameObject.SetActive(true);
                _activeCoins.Add(coin);
                _coinOwners[coin] = playId;
                batch.Add(coin);

                float angle = (i / (float)count) * Mathf.PI * 2f + UnityEngine.Random.Range(-0.25f, 0.25f);
                Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                float distance = UnityEngine.Random.Range(radius * 0.5f, radius);
                Vector2 burstTarget = startLocalPos + direction * distance;

                if (duration > 0f)
                {
                    _ = Tween.Scale(coin, Vector3.one, duration * 0.5f, Ease.OutQuad, useUnscaledTime: true)
                        .SetCancellationToken(ct, TweenSettings.CancellationMode.Stop);
                    _ = Tween.UIAnchoredPosition(coin, burstTarget, duration, ease, useUnscaledTime: true)
                        .SetCancellationToken(ct, TweenSettings.CancellationMode.Stop);
                }
                else
                {
                    coin.anchoredPosition = burstTarget;
                }
            }
        }

        protected void ReleaseCoin(RectTransform coin, int playId, int maxPoolSize)
        {
            if (ReferenceEquals(coin, null) || !_coinOwners.TryGetValue(coin, out int owner) || owner != playId)
            {
                return;
            }

            _coinOwners.Remove(coin);
            CurrencyFxOverlay.ReleaseCoin(coin, _activeCoins, _pool, maxPoolSize);
        }

        protected void ReleaseBatch(List<RectTransform> batch, int playId, int maxPoolSize)
        {
            for (int i = 0; i < batch.Count; i++)
            {
                ReleaseCoin(batch[i], playId, maxPoolSize);
            }
        }

        protected static async UniTask DelaySecondsAsync(float seconds, CancellationToken ct)
        {
            if (seconds <= 0f)
            {
                return;
            }

            await UniTask.Delay(Mathf.CeilToInt(seconds * 1000f), ignoreTimeScale: true, cancellationToken: ct);
        }

        protected sealed class CompletionCounter
        {
            public int Count;
        }

        private void PrewarmPool()
        {
            int count = Mathf.Max(0, _coinCount);
            Vector2 effectiveSize = CurrencyFxOverlay.GetEffectiveSize(_coinSize, _coinSprite);
            for (int i = 0; i < count; i++)
            {
                _pool.Enqueue(CurrencyFxOverlay.CreateCoinObject(CoinObjectName, _container, transform, effectiveSize, _coinSprite, _coinTint));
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

            _coinOwners.Clear();

            if (_activeCoins.Count == 0)
            {
                return;
            }

            int maxPoolSize = GetMaxPoolSize(_coinCount);
            RectTransform[] snapshot = new RectTransform[_activeCoins.Count];
            _activeCoins.CopyTo(snapshot);
            for (int i = 0; i < snapshot.Length; i++)
            {
                CurrencyFxOverlay.ReleaseCoin(snapshot[i], _activeCoins, _pool, maxPoolSize);
            }
        }

        private void DrainAndDestroyPool()
        {
            _coinOwners.Clear();
            while (_pool.Count > 0)
            {
                RectTransform coin = _pool.Dequeue();
                if (coin != null)
                {
                    Tween.StopAll(coin);
                    Destroy(coin.gameObject);
                }
            }
        }
    }
}
