namespace PuzzleKit.GameEditor
{
    public readonly struct PublishResult
    {
        public bool Succeeded { get; }
        public string OutputLocation { get; }
        public string Error { get; }

        public PublishResult(bool succeeded, string outputLocation, string error = null)
        {
            Succeeded = succeeded;
            OutputLocation = outputLocation;
            Error = error;
        }
    }
}
