using UnityEngine;

namespace PuzzleKit.Core
{
    [CreateAssetMenu(fileName = "BootConfig", menuName = "PuzzleKit/Core/Boot Config")]
    public sealed class BootConfig : ScriptableObject
    {
        [SerializeField] private float _networkStageTimeoutSeconds = 4f;
        [SerializeField] private bool _firstTimeDirectToLevel1;
        [SerializeField] private string _homeSceneName = "Home";
        [SerializeField] private string _gameplaySceneName = "Gameplay";

        public float NetworkStageTimeoutSeconds => _networkStageTimeoutSeconds;
        public bool FirstTimeDirectToLevel1 => _firstTimeDirectToLevel1;
        public string HomeSceneName => _homeSceneName;
        public string GameplaySceneName => _gameplaySceneName;
    }
}
