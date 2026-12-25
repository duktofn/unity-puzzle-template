using UnityEngine;

namespace PuzzleKit.Adapters.LevelPlay
{
    [CreateAssetMenu(menuName = "PuzzleKit/Config/LevelPlay Config", fileName = "LevelPlayConfig")]
    public sealed class LevelPlayConfig : ScriptableObject
    {
        public string androidAppKey;
        public string iosAppKey;
        public string androidRewardedAdUnitId;
        public string iosRewardedAdUnitId;
        public string androidInterstitialAdUnitId;
        public string iosInterstitialAdUnitId;
        public string androidBannerAdUnitId;
        public string iosBannerAdUnitId;
        public bool enableBanner;
        public bool enableTestSuiteInDev;

        public string ActiveAppKey
        {
            get
            {
#if UNITY_IOS
                return iosAppKey;
#else
                return androidAppKey;
#endif
            }
        }

        public string ActiveRewardedAdUnitId
        {
            get
            {
#if UNITY_IOS
                return iosRewardedAdUnitId;
#else
                return androidRewardedAdUnitId;
#endif
            }
        }

        public string ActiveInterstitialAdUnitId
        {
            get
            {
#if UNITY_IOS
                return iosInterstitialAdUnitId;
#else
                return androidInterstitialAdUnitId;
#endif
            }
        }

        public string ActiveBannerAdUnitId
        {
            get
            {
#if UNITY_IOS
                return iosBannerAdUnitId;
#else
                return androidBannerAdUnitId;
#endif
            }
        }
    }
}
