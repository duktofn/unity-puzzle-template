using System;

namespace PuzzleKit.Core
{
    [Serializable]
    public sealed class SettingsSaveState
    {
        public float masterVolume = 1f;
        public float musicVolume = 1f;
        public float sfxVolume = 1f;
        public bool musicMuted;
        public bool sfxMuted;
        public bool hapticsEnabled = true;
        public string localeCode = "en";
    }
}
