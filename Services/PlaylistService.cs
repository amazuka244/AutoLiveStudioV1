using AutoLiveStudioV1.Data;
using AutoLiveStudioV1.Models;
using System.Timers;

namespace AutoLiveStudioV1.Services;

/// <summary>
/// Manages playlist playback with auto-advance and repeat modes
/// </summary>
public sealed class PlaylistService : IDisposable
{
    private readonly AppDatabase _database;
    private readonly ObsWebSocketClient _obs;
    private Playlist? _currentPlaylist;
    private Timer? _playbackCheckTimer;
    private bool _isPlaying;
    private int _currentItemIndex;
    private DateTime _videoStartTime;
    private int _estimatedVideoDuration; // seconds

    public event EventHandler<PlaylistItemChangedEventArgs>? ItemChanged;
    public event EventHandler<PlaylistErrorEventArgs>? PlaylistError;

    public PlaylistService(AppDatabase database, ObsWebSocketClient obs)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _obs = obs ?? throw new ArgumentNullException(nameof(obs));
        _currentItemIndex = 0;
        _estimatedVideoDuration = 0;
    }

    public bool IsPlaying => _isPlaying;
    public Playlist? CurrentPlaylist => _currentPlaylist;
    public int CurrentItemIndex => _currentItemIndex;

    /// <summary>
    /// Start playing a playlist
    /// </summary>
    public async Task StartPlaylistAsync(long playlistId, string obsMediaSourceName)
    {
        if (!_obs.IsConnected)
            throw new InvalidOperationException("OBS không ???c k?t n?i");

        _currentPlaylist = _database.GetPlaylists().FirstOrDefault(p => p.Id == playlistId);
        if (_currentPlaylist == null)
            throw new ArgumentException($"Danh sách phát ID {playlistId} không tìm th?y");

        if (_currentPlaylist.Items.Count == 0)
            throw new InvalidOperationException("Danh sách phát không có media");

        _currentItemIndex = _currentPlaylist.CurrentItemIndex;
        _isPlaying = true;
        _videoStartTime = DateTime.Now;

        // Load first item
        await LoadPlaylistItemAsync(obsMediaSourceName, _currentItemIndex);

        // Start checking for video completion
        StartPlaybackMonitoring();
    }

    /// <summary>
    /// Stop current playlist playback
    /// </summary>
    public async Task StopPlaylistAsync()
    {
        _isPlaying = false;
        StopPlaybackMonitoring();

        if (_currentPlaylist != null)
        {
            _currentPlaylist.CurrentItemIndex = _currentItemIndex;
            _currentPlaylist.IsActive = false;
            _database.SavePlaylist(_currentPlaylist);
        }

        await Task.CompletedTask;
    }

    /// <summary>
    /// Pause playlist (keep position)
    /// </summary>
    public void PausePlaylist()
    {
        _isPlaying = false;
        StopPlaybackMonitoring();
    }

    /// <summary>
    /// Resume playlist from paused state
    /// </summary>
    public void ResumePlaylist()
    {
        _isPlaying = true;
        StartPlaybackMonitoring();
    }

    /// <summary>
    /// Move to next item in playlist
    /// </summary>
    public async Task NextItemAsync(string obsMediaSourceName)
    {
        if (_currentPlaylist == null)
            throw new InvalidOperationException("Ch?a có danh sách phát nào");

        int nextIndex = _currentItemIndex + 1;

        // Check repeat modes
        if (nextIndex >= _currentPlaylist.Items.Count)
        {
            if (_currentPlaylist.RepeatMode == PlaylistRepeatMode.NoRepeat)
            {
                await StopPlaylistAsync();
                return;
            }
            else if (_currentPlaylist.RepeatMode == PlaylistRepeatMode.RepeatAll)
            {
                nextIndex = 0;
            }
            else if (_currentPlaylist.RepeatMode == PlaylistRepeatMode.RepeatOne)
            {
                // Stay on current item, will repeat
                nextIndex = _currentItemIndex;
            }
        }

        _currentItemIndex = nextIndex;
        await LoadPlaylistItemAsync(obsMediaSourceName, _currentItemIndex);
        _videoStartTime = DateTime.Now;

        ItemChanged?.Invoke(this, new PlaylistItemChangedEventArgs
        {
            PlaylistId = _currentPlaylist.Id,
            ItemIndex = _currentItemIndex,
            MediaTitle = _currentPlaylist.Items[_currentItemIndex].Media?.Title ?? "Unknown",
            Message = $"Chuy?n sang video: {_currentPlaylist.Items[_currentItemIndex].Media?.Title}"
        });
    }

    /// <summary>
    /// Move to previous item
    /// </summary>
    public async Task PreviousItemAsync(string obsMediaSourceName)
    {
        if (_currentPlaylist == null)
            throw new InvalidOperationException("Ch?a có danh sách phát nào");

        int prevIndex = _currentItemIndex - 1;
        if (prevIndex < 0)
        {
            if (_currentPlaylist.RepeatMode == PlaylistRepeatMode.RepeatAll)
                prevIndex = _currentPlaylist.Items.Count - 1;
            else
                return;
        }

        _currentItemIndex = prevIndex;
        await LoadPlaylistItemAsync(obsMediaSourceName, _currentItemIndex);
        _videoStartTime = DateTime.Now;
    }

    private async Task LoadPlaylistItemAsync(string obsMediaSourceName, int itemIndex)
    {
        if (_currentPlaylist == null || itemIndex < 0 || itemIndex >= _currentPlaylist.Items.Count)
            throw new ArgumentOutOfRangeException(nameof(itemIndex));

        var item = _currentPlaylist.Items[itemIndex];
        item.Media ??= _database.GetMediaItems().FirstOrDefault(m => m.Id == item.MediaFileId);

        if (item.Media == null)
        {
            PlaylistError?.Invoke(this, new PlaylistErrorEventArgs
            {
                PlaylistId = _currentPlaylist.Id,
                ItemIndex = itemIndex,
                ErrorMessage = $"Media v?i ID {item.MediaFileId} không tìm th?y"
            });
            throw new InvalidOperationException($"Media không tìm th?y: {item.MediaFileId}");
        }

        try
        {
            await _obs.SetMediaFileAsync(obsMediaSourceName, item.Media.FilePath);
            
            // Estimate video duration (basic: assume typical video length)
            _estimatedVideoDuration = GetVideoDuration(item.Media.FilePath);
        }
        catch (Exception ex)
        {
            PlaylistError?.Invoke(this, new PlaylistErrorEventArgs
            {
                PlaylistId = _currentPlaylist.Id,
                ItemIndex = itemIndex,
                ErrorMessage = $"L?i n?p media: {ex.Message}"
            });
            throw;
        }
    }

    private void StartPlaybackMonitoring()
    {
        if (_playbackCheckTimer != null)
            return;

        _playbackCheckTimer = new Timer(1000); // Check every 1 second
        _playbackCheckTimer.Elapsed += OnPlaybackCheck;
        _playbackCheckTimer.AutoReset = true;
        _playbackCheckTimer.Start();
    }

    private void StopPlaybackMonitoring()
    {
        if (_playbackCheckTimer != null)
        {
            _playbackCheckTimer.Stop();
            _playbackCheckTimer.Dispose();
            _playbackCheckTimer = null;
        }
    }

    private async void OnPlaybackCheck(object? sender, ElapsedEventArgs e)
    {
        if (!_isPlaying || _currentPlaylist == null)
            return;

        try
        {
            var elapsedSeconds = (int)(DateTime.Now - _videoStartTime).TotalSeconds;

            // If estimated duration passed, advance to next
            if (_estimatedVideoDuration > 0 && elapsedSeconds >= _estimatedVideoDuration)
            {
                await NextItemAsync(_currentPlaylist.Items[_currentItemIndex].Media?.Title ?? "AutoLiveMedia");
            }
        }
        catch (Exception ex)
        {
            PlaylistError?.Invoke(this, new PlaylistErrorEventArgs
            {
                PlaylistId = _currentPlaylist?.Id ?? 0,
                ItemIndex = _currentItemIndex,
                ErrorMessage = $"L?i ki?m tra playback: {ex.Message}"
            });
        }
    }

    /// <summary>
    /// Get video duration from file (basic estimation)
    /// </summary>
    private int GetVideoDuration(string filePath)
    {
        try
        {
            // For now, return a default duration
            // In production, use MediaInfo or FFmpeg to get actual duration
            return 60; // Default 60 seconds
        }
        catch
        {
            return 60; // Fallback to 60 seconds
        }
    }

    public void Dispose()
    {
        StopPlaybackMonitoring();
    }
}

public class PlaylistItemChangedEventArgs : EventArgs
{
    public long PlaylistId { get; set; }
    public int ItemIndex { get; set; }
    public string MediaTitle { get; set; } = "";
    public string Message { get; set; } = "";
}

public class PlaylistErrorEventArgs : EventArgs
{
    public long PlaylistId { get; set; }
    public int ItemIndex { get; set; }
    public string ErrorMessage { get; set; } = "";
}
