namespace AutoLiveStudioV1.Models;

/// <summary>One recorded livestream session (G3-07).</summary>
public sealed class LiveSession
{
    public long Id { get; set; }
    public DateTime StartedAt { get; set; }
    /// <summary>Null while the session is still running.</summary>
    public DateTime? EndedAt { get; set; }
    public string ObsInputName { get; set; } = "";
    public string MediaPath { get; set; } = "";
    public string Note { get; set; } = "";
}

/// <summary>One persisted system log row (G3-09). Mirrors the on-screen log.</summary>
public sealed class SystemLogEntry
{
    public long Id { get; set; }
    public DateTime CreatedAt { get; set; }
    public string Level { get; set; } = "Info";
    public string Message { get; set; } = "";
}
