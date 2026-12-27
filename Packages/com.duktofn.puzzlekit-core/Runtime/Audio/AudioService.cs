using System;
using System.Collections.Generic;
using UnityEngine;

namespace PuzzleKit.Core
{
    public sealed class AudioService : IAudioService, IDisposable
    {
        private const float MinDecibels = -80f;
        private const float MaxDecibels = 0f;
        private const float MinLinearVolume = 0.0001f;
        private const string AdSuspensionReason = "FullscreenAd";
        private const string BackgroundSuspensionReason = "AppBackground";

        private readonly ISaveService _saveService;
        private readonly AudioConfig _config;
        private readonly HashSet<string> _suspensionReasons = new HashSet<string>(StringComparer.Ordinal);
        private readonly IDisposable _adSubscription;
        private AudioSource _musicSource;
        private AudioSource _sfxSource;

        public bool IsSuspended => _suspensionReasons.Count > 0;

        public float MasterVolume
        {
            get => _saveService.State.settings.masterVolume;
            set
            {
                if (float.IsNaN(value))
                {
                    return;
                }

                float clamped = Mathf.Clamp01(value);
                if (Mathf.Approximately(_saveService.State.settings.masterVolume, clamped))
                {
                    return;
                }

                _saveService.State.settings.masterVolume = clamped;
                ApplyMixerState();
                _saveService.RequestDebouncedSave(SaveReason.SettingsChanged);
            }
        }

        public float MusicVolume
        {
            get => _saveService.State.settings.musicVolume;
            set
            {
                if (float.IsNaN(value))
                {
                    return;
                }

                float clamped = Mathf.Clamp01(value);
                if (Mathf.Approximately(_saveService.State.settings.musicVolume, clamped))
                {
                    return;
                }

                _saveService.State.settings.musicVolume = clamped;
                ApplyMixerState();
                _saveService.RequestDebouncedSave(SaveReason.SettingsChanged);
            }
        }

        public float SfxVolume
        {
            get => _saveService.State.settings.sfxVolume;
            set
            {
                if (float.IsNaN(value))
                {
                    return;
                }

                float clamped = Mathf.Clamp01(value);
                if (Mathf.Approximately(_saveService.State.settings.sfxVolume, clamped))
                {
                    return;
                }

                _saveService.State.settings.sfxVolume = clamped;
                ApplyMixerState();
                _saveService.RequestDebouncedSave(SaveReason.SettingsChanged);
            }
        }

        public bool MusicMuted
        {
            get => _saveService.State.settings.musicMuted;
            set
            {
                if (_saveService.State.settings.musicMuted == value)
                {
                    return;
                }

                _saveService.State.settings.musicMuted = value;
                ApplyMixerState();
                _saveService.RequestDebouncedSave(SaveReason.SettingsChanged);
            }
        }

        public bool SfxMuted
        {
            get => _saveService.State.settings.sfxMuted;
            set
            {
                if (_saveService.State.settings.sfxMuted == value)
                {
                    return;
                }

                _saveService.State.settings.sfxMuted = value;
                ApplyMixerState();
                _saveService.RequestDebouncedSave(SaveReason.SettingsChanged);
            }
        }

        public AudioService(
            ISaveService saveService,
            AudioConfig config = null,
            IMessageBus messageBus = null,
            AudioSource musicSource = null,
            AudioSource sfxSource = null)
        {
            _saveService = saveService ?? throw new ArgumentNullException(nameof(saveService));
            _config = config;
            _musicSource = musicSource;
            _sfxSource = sfxSource;
            _adSubscription = messageBus?.Subscribe<AdVisibilityChangedMessage>(OnAdVisibilityChanged);
            _saveService.StateReloaded += SyncFromSave;
            Application.focusChanged += OnApplicationFocusChanged;
            ApplyMixerState();
        }

        public void AttachSources(AudioSource musicSource, AudioSource sfxSource)
        {
            _musicSource = musicSource;
            _sfxSource = sfxSource;
            ApplyMixerState();
        }

        public void SyncFromSave()
        {
            ApplyMixerState();
        }

        public void PlayMusic(AudioClip clip, bool loop = true)
        {
            if (_musicSource == null || clip == null)
            {
                return;
            }

            if (_musicSource.clip == clip && _musicSource.isPlaying)
            {
                _musicSource.loop = loop;
                return;
            }

            _musicSource.clip = clip;
            _musicSource.loop = loop;
            _musicSource.Play();

            if (IsSuspended)
            {
                _musicSource.Pause();
            }
        }

        public void StopMusic()
        {
            if (_musicSource != null)
            {
                _musicSource.Stop();
            }
        }

        public void PlaySfx(AudioClip clip, float volumeScale = 1f)
        {
            if (_sfxSource == null || clip == null || IsSuspended || SfxMuted)
            {
                return;
            }

            _sfxSource.PlayOneShot(clip, Mathf.Clamp01(volumeScale));
        }

        public void SetSuspended(string reason, bool suspended)
        {
            if (string.IsNullOrEmpty(reason))
            {
                return;
            }

            bool wasSuspended = IsSuspended;
            if (suspended)
            {
                _suspensionReasons.Add(reason);
            }
            else
            {
                _suspensionReasons.Remove(reason);
            }

            if (wasSuspended == IsSuspended)
            {
                return;
            }

            ApplyMixerState();
            if (_musicSource != null)
            {
                if (IsSuspended)
                {
                    _musicSource.Pause();
                }
                else
                {
                    _musicSource.UnPause();
                }
            }
        }

        public void Dispose()
        {
            _saveService.StateReloaded -= SyncFromSave;
            Application.focusChanged -= OnApplicationFocusChanged;
            _adSubscription?.Dispose();
        }

        public static float LinearToDecibels(float linear)
        {
            if (float.IsNaN(linear) || linear <= MinLinearVolume)
            {
                return MinDecibels;
            }

            return Mathf.Clamp(Mathf.Log10(linear) * 20f, MinDecibels, MaxDecibels);
        }

        private void OnAdVisibilityChanged(AdVisibilityChangedMessage message)
        {
            SetSuspended(AdSuspensionReason, message.IsFullscreenAdOpen);
        }

        private void OnApplicationFocusChanged(bool hasFocus)
        {
            SetSuspended(BackgroundSuspensionReason, !hasFocus);
        }

        private void ApplyMixerState()
        {
            SettingsSaveState settings = _saveService.State.settings;
            bool suspended = IsSuspended;
            bool hasMixer = _config != null && _config.Mixer != null;

            if (hasMixer)
            {
                float masterDb = suspended ? MinDecibels : LinearToDecibels(settings.masterVolume);
                float musicDb = suspended || settings.musicMuted ? MinDecibels : LinearToDecibels(settings.musicVolume);
                float sfxDb = suspended || settings.sfxMuted ? MinDecibels : LinearToDecibels(settings.sfxVolume);

                _config.Mixer.SetFloat(_config.MasterVolumeParam, masterDb);
                _config.Mixer.SetFloat(_config.MusicVolumeParam, musicDb);
                _config.Mixer.SetFloat(_config.SfxVolumeParam, sfxDb);
            }

            if (_musicSource != null)
            {
                _musicSource.mute = suspended || settings.musicMuted;
                _musicSource.volume = hasMixer ? 1f : settings.musicVolume * settings.masterVolume;
            }

            if (_sfxSource != null)
            {
                _sfxSource.mute = suspended || settings.sfxMuted;
                _sfxSource.volume = hasMixer ? 1f : settings.sfxVolume * settings.masterVolume;
            }
        }
    }
}
