namespace PuzzleKit.Core
{
    public interface ISaveSection
    {
        string SectionKey { get; }
        string SerializeJson();
        void DeserializeJson(string json);
        void ResetToDefault();
    }
}
