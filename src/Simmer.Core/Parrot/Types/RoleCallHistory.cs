using System.Collections.ObjectModel;

namespace Simmer.Core.Parrot.Types;

/// <summary>
/// The type of message in a role call entry.
/// </summary>
public enum MessageType
{
    /// <summary>
    /// What the system announced (TTS).
    /// </summary>
    Said,

    /// <summary>
    /// What the operator said back (transcription).
    /// </summary>
    Heard,

    /// <summary>
    /// Skipped due to overlapping communications.
    /// </summary>
    Skipped
}

/// <summary>
/// Represents a single communication entry for a role.
/// </summary>
public class RoleCallEntry
{
    /// <summary>
    /// Timestamp when the communication occurred.
    /// </summary>
    public DateTime Timestamp { get; set; }

    /// <summary>
    /// The type of message (Said, Heard, or Skipped).
    /// </summary>
    public MessageType MessageType { get; set; }

    /// <summary>
    /// The text content of the communication.
    /// </summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>
    /// Whether the response passed scoring. Only applicable for Heard entries.
    /// </summary>
    public bool? Passed { get; set; }

    /// <summary>
    /// Reason for failure if Passed is false.
    /// </summary>
    public string? Reason { get; set; }

    /// <summary>
    /// The bib number(s) involved in this communication.
    /// </summary>
    public string? Bib { get; set; }

    /// <summary>
    /// Plain language description of what happened (e.g., "Bib 33 started, 34 in gate").
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Display text with appropriate prefix based on MessageType.
    /// </summary>
    public string DisplayText => MessageType switch
    {
        MessageType.Said => $"Said: {Text}",
        MessageType.Heard => $"Heard: {Text}",
        MessageType.Skipped => Text,
        _ => Text
    };
}

/// <summary>
/// Tracks call history and statistics for a specific role.
/// </summary>
public class RoleCallHistory
{
    /// <summary>
    /// The role this history is for.
    /// </summary>
    public RoleType Role { get; }

    /// <summary>
    /// All entries in chronological order.
    /// </summary>
    public ObservableCollection<RoleCallEntry> Entries { get; } = new();

    /// <summary>
    /// Number of passed Heard entries.
    /// </summary>
    public int PassCount => Entries.Count(e => e.MessageType == MessageType.Heard && e.Passed == true);

    /// <summary>
    /// Number of failed Heard entries.
    /// </summary>
    public int FailCount => Entries.Count(e => e.MessageType == MessageType.Heard && e.Passed == false);

    /// <summary>
    /// Total number of scored Heard entries.
    /// </summary>
    public int TotalScored => Entries.Count(e => e.MessageType == MessageType.Heard && e.Passed.HasValue);

    /// <summary>
    /// Pass rate as a percentage (0-100).
    /// </summary>
    public double PassRate => TotalScored > 0 ? (double)PassCount / TotalScored * 100 : 0;

    public RoleCallHistory(RoleType role)
    {
        Role = role;
    }

    /// <summary>
    /// Adds a new entry.
    /// </summary>
    public void AddEntry(RoleCallEntry entry)
    {
        Entries.Add(entry);
    }

    /// <summary>
    /// Clears all entries.
    /// </summary>
    public void Clear()
    {
        Entries.Clear();
    }
}

/// <summary>
/// The role types that can have call history.
/// </summary>
public enum RoleType
{
    /// <summary>
    /// Starter announcements (bib numbers to start).
    /// </summary>
    Starter,

    /// <summary>
    /// Jury radio communications (DNFs, penalties, etc.).
    /// </summary>
    Jury,

    /// <summary>
    /// Finish controller announcements (finish sight calls).
    /// </summary>
    FinishController
}
