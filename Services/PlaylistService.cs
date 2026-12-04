using AutoLiveStudioV1.Data;
using AutoLiveStudioV1.Models;
using System.IO;
using System.Timers;

namespace AutoLiveStudioV1.Services;

/// <summary>
/// Manages playlist playback with auto-advance and repeat modes.
/// Auto-advance is driven by the real OBS media state (GetMediaInputStatus),
/// not by an estimated duration, so it fires exactly when a video ends.
/// </summary>
public sealed class PlaylistService : IDisposable
{
    private readonly AppDatabase _database;
    private readonly ObsWebSocketClient _obs;
    private readonly SemaphoreSlim _advanceLock = new(1, 1);
    private Playlist? _currentPlaylist;
    private System.Timers.Timer? _playbackCheckTimer;
    private string _obsInputName = "AutoLiveMedia";
    private bool _isPlaying;
    private bool _isPaused;
    private bool _endHandled;
    private int _currentItemIndex;

    public event EventHandler<PlaylistItemChangedEventArgs>? ItemChanged;
    public event EventHandler<PlaylistErrorEventArgs>? PlaylistError;

    public PlaylistService(AppDatabase database, ObsWebSocketClient obs)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _obs = obs ?? throw new ArgumentNullException(nameof(obs));
        _currentItemIndex = 0;
    }

    public bool IsPlaying => _isPlaying;
    public bool IsPaused => _isPaused;
    public Playlist? CurrentPlaylist => _currentPlaylist;
    public int CurrentItemIndex => _currentItemIndex;

    /// <summary>
    /// Optional fallback video (G9-07). When a playlist item cannot be
    /// loaded (missing file or OBS error), this file is played instead so
    /// the stream never goes black.
    /// </summary>
    public string? FallbackMediaPath { get; set; }

    private int _consecutivePlaybackErrors;

    /// <summary>
    /// Start playing a playlist from its saved position.
    /// </summary>
    public async Task StartPlaylistAsync(long playlistId, string obsMediaSourceName)
    {
        if (!_obs.IsConnected)
            throw new InvalidOperationException("OBS không được kết nối.");

        _currentPlaylist = _database.GetPlaylists().FirstOrDefault(p => p.Id == playlistId);
        if (_currentPlaylist == null)
            throw new ArgumentException($"Danh sách phát ID {playlistId} không tìm thấy.");

        // GetPlaylists() does not load items, so load them explicitly here.
        _currentPlaylist.Items = _database.GetPlaylistItems(_currentPlaylist.Id);
        foreach (var item in _currentPlaylist.Items)
            item.Media ??= _database.GetMediaItems().FirstOrDefault(m => m.Id == item.MediaFileId);

        if (_currentPlaylist.Items.Count == 0)
            throw new InvalidOperationException("Danh sách phát không có media.");

        _obsInputName = string.IsNullOrWhiteSpace(obsMediaSourceName) ? "AutoLiveMedia" : obsMediaSourceName;
        _currentItemIndex = Math.Clamp(_currentPlaylist.CurrentItemIndex, 0, _currentPlaylist.Items.Count - 1);
        _isPlaying = true;
        _isPaused = false;

        await LoadPlaylistItemAsync(_currentItemIndex);
        RaiseItemChanged("Bắt đầu phát");
        StartPlaybackMonitoring();
    }

    /// <summary>
    /// Stop current playlist playback and persist the position.
    /// </summary>
    public async Task StopPlaylistAsync()
    {
        _isPlaying = false;
        _isPaused = false;
        StopPlaybackMonitoring();

        if (_currentPlaylist != null)
        {
            _currentPlaylist.CurrentItemIndex = _currentItemIndex;
            _currentPlaylist.IsActive = false;
            _database.SavePlaylist(_currentPlaylist);
        }

        if (_obs.IsConnected)
        {
            try { await _obs.StopMediaAsync(_obsInputName); }
            catch { /* OBS may already be stopped; stopping must not fail the UI. */ }
        }
    }

    /// <summary>
    /// Pause playback in OBS and stop auto-advance monitoring.
    /// </summary>
    public async Task PausePlaylistAsync()
    {
        if (!_isPlaying || _isPaused) return;
        _isPaused = true;
        StopPlaybackMonitoring();
        if (_obs.IsConnected) await _obs.PauseMediaAsync(_obsInputName);
    }

    /// <summary>
    /// Resume playback in OBS from the paused position.
    /// </summary>
    public async Task ResumePlaylistAsync()
    {
        if (!_isPlaying || !_isPaused) return;
        _isPaused = false;
        if (_obs.IsConnected) await _obs.PlayMediaAsync(_obsInputName);
        StartPlaybackMonitoring();
    }

    /// <summary>
    /// Move to next item in playlist, honouring the repeat mode.
    /// </summary>
    public async Task NextItemAsync(string obsMediaSourceName)
    {
        if (_currentPlaylist == null)
            throw new InvalidOperationException("Chưa có danh sách phát nào.");

        _obsInputName = string.IsNullOrWhiteSpace(obsMediaSourceName) ? _obsInputName : obsMediaSourceName;

        // RepeatOne always reloads the current item.
        if (_currentPlaylist.RepeatMode == PlaylistRepeatMode.RepeatOne)
        {
            await LoadPlaylistItemAsync(_currentItemIndex);
            RaiseItemChanged("Lặp lại video");
            return;
        }

        int nextIndex = _currentItemIndex + 1;
        if (nextIndex >= _currentPlaylist.Items.Count)
        {
            if (_currentPlaylist.RepeatMode == PlaylistRepeatMode.NoRepeat)
            {
                await StopPlaylistAsync();
                return;
            }
            nextIndex = 0; // RepeatAll wraps around.
        }

        _currentItemIndex = nextIndex;
        await LoadPlaylistItemAsync(_currentItemIndex);
        RaiseItemChanged("Chuyển sang video");
    }

    /// <summary>
    /// Move to previous item.
    /// </summary>
    public async Task PreviousItemAsync(string obsMediaSourceName)
    {
        if (_currentPlaylist == null)
            throw new InvalidOperationException("Chưa có danh sách phát nào.");

        _obsInputName = string.IsNullOrWhiteSpace(obsMediaSourceName) ? _obsInputName : obsMediaSourceName;

        int prevIndex = _currentItemIndex - 1;
        if (prevIndex < 0)
        {
            if (_currentPlaylist.RepeatMode == PlaylistRepeatMode.RepeatAll)
                prevIndex = _currentPlaylist.Items.Count - 1;
            else
                return;
        }

        _currentItemIndex = prevIndex;
        await LoadPlaylistItemAsync(_currentItemIndex);
        RaiseItemChanged("Quay lại video");
    }

    private async Task LoadPlaylistItemAsync(int itemIndex)
    {
        if (_currentPlaylist == null || itemIndex < 0 || itemIndex >= _currentPlaylist.Items.Count)
            throw new ArgumentOutOfRangeException(nameof(itemIndex));

        var item = _currentPlaylist.Items[itemIndex];
        item.Media ??= _database.GetMediaItems().FirstOrDefault(m => m.Id == item.MediaFileId);

        string? mediaPath = item.Media?.FilePath;
        string? failure = null;
        if (item.Media == null)
            failure = $"Media với ID {item.MediaFileId} không tìm thấy.";
        else if (!File.Exists(mediaPath))
            failure = $"File media không còn tồn tại: {mediaPath}";

        if (failure == null)
        {
            try
            {
                await _obs.SetMediaFileAsync(_obsInputName, mediaPath!);
                _endHandled = false;
                return;
            }
            catch (Exception ex)
            {
                failure = $"Lỗi nạp media: {ex.Message}";
            }
        }

        // G9-07: play the fallback video instead of leaving the stream black.
        if (!string.IsNullOrWhiteSpace(FallbackMediaPath)
            && File.Exists(FallbackMediaPath)
            && !string.Equals(FallbackMediaPath, mediaPath, StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                await _obs.SetMediaFileAsync(_obsInputName, FallbackMediaPath);
                _endHandled = false;
                PlaylistError?.Invoke(this, new PlaylistErrorEventArgs
                {
                    PlaylistId = _currentPlaylist.Id,
                    ItemIndex = itemIndex,
                    ErrorMessage = $"{failure} Đã phát video dự phòng thay thế."
                });
                return;
            }
            catch (Exception) { /* Fall through and report the original failure. */ }
        }

        PlaylistError?.Invoke(this, new PlaylistErrorEventArgs
        {
            PlaylistId = _currentPlaylist.Id,
            ItemIndex = itemIndex,
            ErrorMessage = failure!
        });
        throw new InvalidOperationException(failure);
    }

    private void RaiseItemChanged(string prefix)
    {
        if (_currentPlaylist == null) return;
        var title = _currentPlaylist.Items[_currentItemIndex].Media?.Title ?? "Unknown";
        ItemChanged?.Invoke(this, new PlaylistItemChangedEventArgs
        {
            PlaylistId = _currentPlaylist.Id,
            ItemIndex = _currentItemIndex,
            MediaTitle = title,
            Message = $"{prefix}: {title}"
        });
    }

    private void StartPlaybackMonitoring()
    {
        if (_playbackCheckTimer != null)
            return;

        _playbackCheckTimer = new System.Timers.Timer(1000); // Check every 1 second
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
        if (!_isPlaying || _isPaused || _currentPlaylist == null || _endHandled)
            return;

        // Guard against duplicate advance when the timer fires while a
        // previous advance is still running (checklist G9-08).
        if (!await _advanceLock.WaitAsync(0))
            return;

        try
        {
            if (!_isPlaying || _isPaused || _currentPlaylist == null || _endHandled)
                return;

            var status = await _obs.GetMediaInputStatusAsync(_obsInputName);
            _consecutivePlaybackErrors = 0;
            if (status.State == "OBS_MEDIA_STATE_ENDED")
            {
                _endHandled = true;
                await NextItemAsync(_obsInputName);
            }
        }
        catch (Exception ex)
        {
            _consecutivePlaybackErrors++;
            PlaylistError?.Invoke(this, new PlaylistErrorEventArgs
            {
                PlaylistId = _currentPlaylist?.Id ?? 0,
                ItemIndex = _currentItemIndex,
                ErrorMessage = $"Lỗi kiểm tra playback: {ex.Message}"
            });
            // G9 resilience: after 3 failed checks in a row (e.g. OBS hiccup
            // or a broken current item), skip ahead once instead of stalling.
            if (_consecutivePlaybackErrors >= 3 && _isPlaying && !_isPaused && _currentPlaylist != null)
            {
                _consecutivePlaybackErrors = 0;
                try { await NextItemAsync(_obsInputName); }
                catch (Exception) { /* Next failure will surface on the next check. */ }
            }
        }
        finally
        {
            _advanceLock.Release();
        }
    }

    public void Dispose()
    {
        StopPlaybackMonitoring();
        _advanceLock.Dispose();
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
