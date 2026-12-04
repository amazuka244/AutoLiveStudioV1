namespace AutoLiveStudioV1.Models;

public sealed class MediaItem
{
    public long Id { get; set; }
    public string Title { get; set; } = "";
    public string FilePath { get; set; } = "";
    public string MediaType { get; set; } = "video";
    /// <summary>Duration in seconds when known (G5-14). Null until the file has been previewed/probed.</summary>
    public double? DurationSeconds { get; set; }
    /// <summary>File size in bytes captured when the item was added/refreshed (G5-14).</summary>
    public long FileSizeBytes { get; set; }
    public DateTime CreatedAt { get; set; }

    public bool FileExists => System.IO.File.Exists(FilePath);

    public string DurationDisplay => DurationSeconds is > 0
        ? TimeSpan.FromSeconds(DurationSeconds.Value).ToString(@"mm\:ss")
        : "—";

    public string FileSizeDisplay => FileSizeBytes > 0
        ? $"{FileSizeBytes / 1024d / 1024d:0.0} MB"
        : "—";

    public string ExistsDisplay => FileExists ? "Có" : "MẤT FILE";

    public override string ToString() => Title;
}
