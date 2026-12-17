namespace PinchDrop.Core
{
    /// <summary>
    /// Port of the original Swift pickup/reveal state machine.
    /// Idle -> Tracking -> Arming -> Pinching -> Transferring -> Received -> Revealed.
    /// Reset returns to Idle.
    /// </summary>
    public enum RuntimeState
    {
        Idle,
        Tracking,
        Arming,
        Pinching,
        Transferring,
        Received,
        Revealed
    }
}
