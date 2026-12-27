using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using PrimeTween;
using UnityEngine;

namespace PuzzleKit.GameFeel
{
    public sealed class CurrencyFlyAnimation : CurrencyFxBase
    {
        [SerializeField] private RectTransform _defaultTarget;

        [Header("Burst")]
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
        [SerializeField] private AudioClip _tickClip;
        [SerializeField] private AudioClip _completeClip;
        [Min(0f)] [SerializeField] private float _coinPitchStep = 0.03f;
        [Min(1f)] [SerializeField] private float _maxCoinPitch = 1.45f;

        public event Action OnCoinArrived;
        public event Action OnAllCoinsArrived;
        public event Action<float> OnCoinTickPitch;

        protected override string CoinObjectName => "CoinFlyFx";

        public RectTransform DefaultTarget
        {
            get => _defaultTarget;
            set => _defaultTarget = value;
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
            CancellationToken externalCt = default,
            Action onCoinArrived = null)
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

            Vector2 startLocalPos = CurrencyFxOverlay.WorldOrScreenToLocal(_container, startPos, isScreenPos, sourceTransform);
            Vector2 targetLocalPos = CurrencyFxOverlay.WorldOrScreenToLocal(_container, targetTransform.position, false, targetTransform);

            float speed = Mathf.Max(0.1f, _speedMultiplier);
            float effectiveBurstDuration = _burstDuration / speed;
            float effectiveStartFlyDelay = _startFlyDelay / speed;
            float effectiveFlyDuration = _flyDuration / speed;
            float effectiveStaggerInterval = _staggerInterval / speed;

            int playId = AllocatePlayId();
            int maxPoolSize = GetMaxPoolSize(count);
            List<RectTransform> batch = new List<RectTransform>(count);

            try
            {
                SpawnBurst(batch, playId, startLocalPos, count, _burstRadius, effectiveBurstDuration, _burstEase, ct);
                await DelaySecondsAsync(effectiveBurstDuration + effectiveStartFlyDelay, ct);

                if (_randomizeFlyOrder && batch.Count > 1)
                {
                    Shuffle(batch);
                }

                List<UniTask> flyTasks = new List<UniTask>(batch.Count);
                CompletionCounter counter = new CompletionCounter();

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

                    flyTasks.Add(FlySingleCoinAsync(coin, playId, targetLocalPos, targetTransform, coinFlyDuration, counter, maxPoolSize, ct, onCoinArrived));

                    if (effectiveStaggerInterval > 0f && i < batch.Count - 1)
                    {
                        await DelaySecondsAsync(effectiveStaggerInterval, ct);
                    }
                }

                await UniTask.WhenAll(flyTasks);

                if (!ct.IsCancellationRequested && counter.Count == batch.Count)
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
                ReleaseBatch(batch, playId, maxPoolSize);
            }
        }

        private async UniTask FlySingleCoinAsync(
            RectTransform coin,
            int playId,
            Vector2 targetLocalPos,
            RectTransform targetTransform,
            float duration,
            CompletionCounter counter,
            int maxPoolSize,
            CancellationToken ct,
            Action onCoinArrived)
        {
            try
            {
                Tween.StopAll(coin);
                if (duration > 0f)
                {
                    Tween moveTween = Tween.UIAnchoredPosition(coin, targetLocalPos, duration, _flyEase, useUnscaledTime: true)
                        .SetCancellationToken(ct, TweenSettings.CancellationMode.Stop);
                    await moveTween;
                }
                else
                {
                    coin.anchoredPosition = targetLocalPos;
                }

                if (ct.IsCancellationRequested || coin == null)
                {
                    return;
                }

                if (targetTransform != null && targetTransform.gameObject.activeInHierarchy && _targetPunchScale > 0f)
                {
                    _ = Tween.PunchScale(targetTransform, Vector3.one * _targetPunchScale, _targetPunchDuration, useUnscaledTime: true);
                }

                int index = counter.Count++;
                float pitch = Mathf.Min(_maxCoinPitch, 1f + index * _coinPitchStep);
                OnCoinTickPitch?.Invoke(pitch);
                PlayClip(_tickClip);
                onCoinArrived?.Invoke();
                OnCoinArrived?.Invoke();
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                ReleaseCoin(coin, playId, maxPoolSize);
            }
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
