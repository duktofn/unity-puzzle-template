namespace PuzzleKit.GameEditor
{
    public interface IGameConfigTab
    {
        string TabName { get; }
        int Order { get; }
        void OnGUI();
    }
}
