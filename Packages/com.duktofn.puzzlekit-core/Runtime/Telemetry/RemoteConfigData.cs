using System.Collections.Generic;

namespace PuzzleKit.Core
{
    public sealed class RemoteConfigData
    {
        public int schemaVersion = 1;
        public string configVersion = string.Empty;
        public Dictionary<string, string> priceOverrides = new Dictionary<string, string>();
        public Dictionary<string, string> adsOverrides = new Dictionary<string, string>();
        public Dictionary<string, string> eventOverrides = new Dictionary<string, string>();
    }
}
