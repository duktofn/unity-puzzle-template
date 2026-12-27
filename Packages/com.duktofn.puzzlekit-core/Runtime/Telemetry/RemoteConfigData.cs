using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace PuzzleKit.Core
{
    public sealed class RemoteConfigData
    {
        public int schemaVersion = 1;
        public string configVersion = string.Empty;
        public Dictionary<string, JToken> priceOverrides = new Dictionary<string, JToken>();
        public Dictionary<string, JToken> adsOverrides = new Dictionary<string, JToken>();
        public Dictionary<string, JToken> eventOverrides = new Dictionary<string, JToken>();
    }
}
