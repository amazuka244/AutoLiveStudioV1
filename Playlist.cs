namespace AutoLiveStudioV1.Models;

public sealed class Playlist
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public PlaylistRepeatMode RepeatMode { get; set; } = PlaylistRepeatMode.NoRepeat;
    public int CurrentItemIndex { get; set; } = 0;
    public bool IsActive { get; set; } = false;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public List<PlaylistItem> Items { get; set; } = new();

    public override string ToString() => $"{Name} ({Items.Count} items)";
}

public sealed class PlaylistItem
{
    public long Id { get; set; }
    public long PlaylistId { get; set; }
    public long MediaFileId { get; set; }
    public int SequenceOrder { get; set; }
    public DateTime CreatedAt { get; set; }
    
    // Navigation property
    public MediaItem? Media { get; set; }

    public override string ToString() => $"Item {SequenceOrder}";
}

public enum PlaylistRepeatMode
{
    NoRepeat = 0,
    RepeatOne = 1,
    RepeatAll = 2
}

// Test t?o playlist
var db = new AppDatabase();
var playlist = new Playlist 
{ 
    Name = "Demo Playlist", 
    RepeatMode = PlaylistRepeatMode.RepeatAll 
};
db.SavePlaylist(playlist);
var playlists = db.GetPlaylists();
Assert(playlists.Count > 0);