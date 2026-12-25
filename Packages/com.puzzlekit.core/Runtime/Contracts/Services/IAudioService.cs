using UnityEngine;

namespace PuzzleKit.Core
{
    public interface IAudioService
    {
        float MasterVolume { get; set; }
        float MusicVolume { get; set; }
        float SfxVolume { get; set; }
        bool MusicMuted { get; set; }
        bool SfxMuted { get; set; }
        void PlayMusic(AudioClip clip, bool loop = true);
        void StopMusic();
        void PlaySfx(AudioClip clip, float volumeScale = 1f);
        void SetSuspended(string reason, bool suspended);
    }
}
