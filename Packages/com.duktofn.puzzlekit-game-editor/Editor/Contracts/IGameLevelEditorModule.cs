namespace PuzzleKit.GameEditor
{
    public interface IGameLevelEditorModule
    {
        string DisplayName { get; }
        void OnDrawLevelInspector(LevelDocument doc);
        string CreateDefaultPayloadJson();
        bool ValidatePayload(string json, out string error);
    }
}
