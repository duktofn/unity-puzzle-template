namespace PuzzleKit.Core
{
    public interface IHapticService
    {
        bool Enabled { get; set; }
        void Play(HapticType type);
    }
}
