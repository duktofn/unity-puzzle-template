using System.Collections.Generic;

namespace PuzzleKit.Core
{
    public sealed class PlayerSaveState
    {
        public int schemaVersion = 1;
        public string updatedUtc;
        public string firstLoginUtc;
        public string lastLoginUtc;
        public int currentLevelIndex;
        public Dictionary<string, LevelStatEntry> levelStats = new Dictionary<string, LevelStatEntry>();
        public Dictionary<string, long> currencies = new Dictionary<string, long>();
        public Dictionary<string, int> inventory = new Dictionary<string, int>();
        public DailyRewardSaveState dailyState = new DailyRewardSaveState();
        public WeeklyRewardSaveState weeklyState = new WeeklyRewardSaveState();
        public Dictionary<string, DealSaveState> activeDeals = new Dictionary<string, DealSaveState>();
        public SettingsSaveState settings = new SettingsSaveState();
        public AdSaveState adState = new AdSaveState();
        public Dictionary<string, bool> entitlements = new Dictionary<string, bool>();
        public List<string> processedTransactionIds = new List<string>();
        public Dictionary<string, string> customSections = new Dictionary<string, string>();
    }
}
