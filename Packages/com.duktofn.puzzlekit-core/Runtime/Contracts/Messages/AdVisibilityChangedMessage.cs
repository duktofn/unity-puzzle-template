namespace PuzzleKit.Core
{
    public readonly struct AdVisibilityChangedMessage
    {
        public bool IsFullscreenAdOpen { get; }
        public string Format { get; }

        public AdVisibilityChangedMessage(bool isFullscreenAdOpen, string format)
        {
            IsFullscreenAdOpen = isFullscreenAdOpen;
            Format = format;
        }
    }
}
