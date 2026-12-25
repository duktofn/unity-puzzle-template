using System;
using System.Collections.Generic;
using UnityEngine;

namespace PuzzleKit.Core
{
    [CreateAssetMenu(menuName = "PuzzleKit/Config/Ads Config", fileName = "AdsConfig")]
    public sealed class AdsConfig : ScriptableObject
    {
        public string removeAdsProductId = "remove_ads";
        public RemoveAdsMode removeAdsMode = RemoveAdsMode.DisableForcedAdsOnly;
        public bool childDirected;
        public bool bannerEnabled;
        public int interstitialMinLevel = 3;
        public float firstAdDelaySeconds = 60f;
        public float cooldownBetweenInterstitialsSeconds = 90f;
        public float cooldownAfterRewardedSeconds = 45f;
        public List<string> interstitialTriggers = new List<string> { "Win", "Lose", "Restart", "Home" };
        public List<RewardedPlacementConfig> rewardedPlacements = new List<RewardedPlacementConfig>();

        public RewardedPlacementConfig FindRewardedPlacement(string placementId)
        {
            for (int i = 0; i < rewardedPlacements.Count; i++)
            {
                if (string.Equals(rewardedPlacements[i].placementId, placementId, StringComparison.Ordinal))
                {
                    return rewardedPlacements[i];
                }
            }

            return null;
        }
    }
}
