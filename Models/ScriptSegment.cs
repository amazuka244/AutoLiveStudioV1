namespace AutoLiveStudioV1.Models;

/// <summary>
/// A full livestream script document (G5-01..G5-09). The body kept on the
/// script itself is the quick-note text from the Overview tab; the ordered
/// segments are the structured version edited in the Scripts tab.
/// </summary>
public sealed class ScriptDocument
{
    public long Id { get; set; }
    public string Title { get; set; } = "";
    public string Body { get; set; } = "";
    /// <summary>Related product, if any (G5-03). Null when not linked.</summary>
    public long? ProductId { get; set; }
    /// <summary>ScriptStatus value: "Draft" or "Approved" (G5-09).</summary>
    public string Status { get; set; } = ScriptStatus.Draft;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public List<ScriptSegment> Segments { get; set; } = new();

    public string StatusDisplay => Status == ScriptStatus.Approved ? "Đã duyệt" : "Nháp";

    public override string ToString() => Title;
}

/// <summary>One ordered segment of a script (G3-03, G5-04..G5-07).</summary>
public sealed class ScriptSegment
{
    public long Id { get; set; }
    public long ScriptId { get; set; }
    public string Title { get; set; } = "";
    public string Body { get; set; } = "";
    public int SequenceOrder { get; set; }
    /// <summary>Planned duration of this segment in seconds; 0 = not set.</summary>
    public int DurationSeconds { get; set; }

    public override string ToString() => $"{SequenceOrder + 1}. {Title}";
}

/// <summary>Script status values stored in the Scripts.Status column.</summary>
public static class ScriptStatus
{
    public const string Draft = "Draft";
    public const string Approved = "Approved";
}
