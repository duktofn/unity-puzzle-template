namespace PuzzleKit.Core.Editor
{
    public readonly struct ValidationIssue
    {
        public bool IsError { get; }
        public string Category { get; }
        public string Message { get; }

        public ValidationIssue(bool isError, string category, string message)
        {
            IsError = isError;
            Category = category;
            Message = message;
        }
    }
}
