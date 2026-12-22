namespace TabTabGo.WebStream.MessageStorage;

/// <summary>Settings of message storage, bound from <c>WebStream:MessageStorage</c> and then from code (code wins).</summary>
public class MessageStorageOptions
{
    /// <summary>The configuration section, under the <c>WebStream</c> section, the options are bound from.</summary>
    public const string SectionName = "MessageStorage";

    /// <summary>
    /// Stores every pushed message and its recipients before the delivery targets run. Off by default: connections are
    /// always stored, messages only when this is set.
    /// </summary>
    public bool PersistMessages { get; set; }
}
