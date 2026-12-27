using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using PrimeTween;
using UnityEngine;

namespace PuzzleKit.GameFeel
{
    public sealed class CurrencyScatterAnimation : CurrencyFxBase
    {
        [Header("Scatter")]
        [Min(0f)] [SerializeField] private float _scatterRadius = 160f;
        [Min(0f)] [SerializeField] private float _scatterDuration = 0.4f;
        [SerializeField] private Ease _scatterEase = Ease.OutQuad;

        [Header("Disappear")]
        [Min(0f)] [SerializeField] private float _delayBeforeShrink = 0.6f;
        [Min(0f)] [SerializeField] private float _shrinkDuration = 0.25f;
        [Min(0f)] [SerializeField] private float _shrinkStaggerInterval = 0.02f;
        [SerializeField] private Ease _shrinkEase = Ease.InBack;

        public event Action OnCoinDisappeared;
        public event Action OnAllCoinsDisappeared;

        protected override string CoinObjectName => "CoinScatterFx";

        public CurrencyScatterAnimation()
        {
            _coinCount = 15;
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

            int playId = AllocatePlayId();
            Vector2 startLocalPos = CurrencyFxOverlay.WorldOrScreenToLocal(_container, startPos, isScreenPos, sourceTransform);
            int maxPoolSize = GetMaxPoolSize(count);
            List<RectTransform> batch = new List<RectTransform>(count);

            try
            {
                SpawnBurst(batch, playId, startLocalPos, count, _scatterRadius, _scatterDuration, _scatterEase, ct);
                await DelaySecondsAsync(_scatterDuration + _delayBeforeShrink, ct);

                List<UniTask> disappearTasks = new List<UniTask>(batch.Count);
                CompletionCounter counter = new CompletionCounter();

                for (int i = 0; i < batch.Count; i++)
                {
                    ct.ThrowIfCancellationRequested();

                    RectTransform coin = batch[i];
                    if (coin == null || !coin.gameObject.activeSelf)
                    {
                        continue;
                    }

                    disappearTasks.Add(ShrinkAndReleaseAsync(coin, playId, counter, maxPoolSize, ct));

                    if (_shrinkStaggerInterval > 0f && i < batch.Count - 1)
                    {
                        await DelaySecondsAsync(_shrinkStaggerInterval, ct);
                    }
                }

                await UniTask.WhenAll(disappearTasks);

                if (!ct.IsCancellationRequested && counter.Count == batch.Count)
                {
                    OnAllCoinsDisappeared?.Invoke();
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

        private async UniTask ShrinkAndReleaseAsync(RectTransform coin, int playId, CompletionCounter counter, int maxPoolSize, CancellationToken ct)
        {
            try
            {
                Tween.StopAll(coin);
                if (_shrinkDuration > 0f)
                {
                    Tween scaleTween = Tween.Scale(coin, Vector3.zero, _shrinkDuration, _shrinkEase, useUnscaledTime: true)
                        .SetCancellationToken(ct, TweenSettings.CancellationMode.Stop);
                    await scaleTween;
                }
                else
                {
                    coin.localScale = Vector3.zero;
                }

                if (ct.IsCancellationRequested || coin == null)
                {
                    return;
                }

                counter.Count++;
                OnCoinDisappeared?.Invoke();
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                ReleaseCoin(coin, playId, maxPoolSize);
            }
        }
    }
}
