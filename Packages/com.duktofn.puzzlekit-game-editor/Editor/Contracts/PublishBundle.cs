using System.Collections.Generic;

namespace PuzzleKit.GameEditor
{
    public sealed class PublishBundle
    {
        public string ManifestJson { get; set; }
        public string RemoteConfigJson { get; set; }
        public IReadOnlyDictionary<string, string> LevelFiles { get; set; }
    }
}
