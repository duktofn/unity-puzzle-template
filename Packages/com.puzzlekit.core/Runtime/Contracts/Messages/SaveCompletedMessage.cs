namespace PuzzleKit.Core
{
    public readonly struct SaveCompletedMessage
    {
        public SaveReason Reason { get; }
        public bool Succeeded { get; }

        public SaveCompletedMessage(SaveReason reason, bool succeeded)
        {
            Reason = reason;
            Succeeded = succeeded;
        }
    }
}
