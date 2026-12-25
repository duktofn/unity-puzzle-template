using UnityEngine;

namespace PuzzleKit.Core
{
    [CreateAssetMenu(menuName = "PuzzleKit/Config/Save Config", fileName = "SaveConfig")]
    public sealed class SaveConfig : ScriptableObject
    {
        [SerializeField] private string _fileName = "save.json";
        [SerializeField] private int _currentSchemaVersion = 1;
        [SerializeField] private bool _enableObfuscation = true;
        [SerializeField] private string _obfuscationKey = "PuzzleKit_v1";
        [SerializeField] private float _settingsDebounceSeconds = 0.5f;

        public string FileName
        {
            get => _fileName;
            set => _fileName = string.IsNullOrWhiteSpace(value) ? "save.json" : value;
        }

        public int CurrentSchemaVersion
        {
            get => _currentSchemaVersion;
            set => _currentSchemaVersion = Mathf.Max(1, value);
        }

        public bool EnableObfuscation
        {
            get => _enableObfuscation;
            set => _enableObfuscation = value;
        }

        public string ObfuscationKey
        {
            get => _obfuscationKey;
            set => _obfuscationKey = value ?? string.Empty;
        }

        public float SettingsDebounceSeconds
        {
            get => _settingsDebounceSeconds;
            set => _settingsDebounceSeconds = Mathf.Max(0f, value);
        }

        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(_fileName))
            {
                _fileName = "save.json";
            }

            if (_currentSchemaVersion < 1)
            {
                _currentSchemaVersion = 1;
            }

            if (_settingsDebounceSeconds < 0f)
            {
                _settingsDebounceSeconds = 0f;
            }
        }
    }
}
