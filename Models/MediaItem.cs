namespace AutoLiveStudioV1.Models;

public sealed class MediaItem
{
    public long Id { get; set; }
    public string Title { get; set; } = "";
    public string FilePath { get; set; } = "";
    public string MediaType { get; set; } = "video";
    public override string ToString() => Title;
}
