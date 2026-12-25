using UnityEngine;
using UnityEngine.Audio;

namespace PuzzleKit.Core
{
    [CreateAssetMenu(menuName = "PuzzleKit/Config/Audio Config", fileName = "AudioConfig")]
    public sealed class AudioConfig : ScriptableObject
    {
        [SerializeField] private AudioMixer _mixer;
        [SerializeField] private string _masterVolumeParam = "MasterVolume";
        [SerializeField] private string _musicVolumeParam = "MusicVolume";
        [SerializeField] private string _sfxVolumeParam = "SfxVolume";
        [SerializeField] private AudioClip _defaultMusicClip;
        [SerializeField] private AudioClip _defaultButtonClickClip;

        public AudioMixer Mixer
        {
            get => _mixer;
            set => _mixer = value;
        }

        public string MasterVolumeParam
        {
            get => _masterVolumeParam;
            set => _masterVolumeParam = string.IsNullOrWhiteSpace(value) ? "MasterVolume" : value;
        }

        public string MusicVolumeParam
        {
            get => _musicVolumeParam;
            set => _musicVolumeParam = string.IsNullOrWhiteSpace(value) ? "MusicVolume" : value;
        }

        public string SfxVolumeParam
        {
            get => _sfxVolumeParam;
            set => _sfxVolumeParam = string.IsNullOrWhiteSpace(value) ? "SfxVolume" : value;
        }

        public AudioClip DefaultMusicClip => _defaultMusicClip;
        public AudioClip DefaultButtonClickClip => _defaultButtonClickClip;

        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(_masterVolumeParam))
            {
                _masterVolumeParam = "MasterVolume";
            }

            if (string.IsNullOrWhiteSpace(_musicVolumeParam))
            {
                _musicVolumeParam = "MusicVolume";
            }

            if (string.IsNullOrWhiteSpace(_sfxVolumeParam))
            {
                _sfxVolumeParam = "SfxVolume";
            }
        }
    }
}
