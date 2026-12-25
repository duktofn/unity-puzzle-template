using UnityEngine;

namespace PuzzleKit.Core
{
    [CreateAssetMenu(fileName = "LevelConfig", menuName = "PuzzleKit/Config/Level Config")]
    public sealed class LevelConfig : ScriptableObject
    {
        public string remoteManifestUrl;
        public float syncTimeoutSeconds = 4f;
        public EndOfLevelsMode defaultEndOfLevelsMode = EndOfLevelsMode.LoopFromLevel;
        public int defaultLoopFromIndex;
        public string builtInLevelsSubfolder = "Levels";
    }
}
