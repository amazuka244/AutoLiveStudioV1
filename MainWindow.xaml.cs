using AutoLiveStudioV1.Data;
using AutoLiveStudioV1.Models;
using AutoLiveStudioV1.Services;
using Microsoft.Win32;
using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Media;

namespace AutoLiveStudioV1;

public partial class MainWindow : Window
{
    private readonly AppDatabase _database = new();
    private readonly ObsWebSocketClient _obs = new();
    private PlaylistService? _playlistService;
    private readonly ObservableCollection<Product> _products = new();
    private readonly ObservableCollection<MediaItem> _mediaItems = new();
    private readonly ObservableCollection<Playlist> _playlists = new();
    private readonly ObservableCollection<PlaylistItem> _currentPlaylistItems = new();
    private string? _selectedMediaPath;
    private bool _isStarting;
    private Playlist? _selectedPlaylist;
    private long _editingProductId;
    private string _productFilter = "";

    public MainWindow()
    {
        InitializeComponent();
        ProductsGrid.ItemsSource = _products;
        MediaGrid.ItemsSource = _mediaItems;
        PlaylistsGrid.ItemsSource = _playlists;
        PlaylistItemsListBox.ItemsSource = _currentPlaylistItems;
        
        // Initialize PlaylistService
        _playlistService = new PlaylistService(_database, _obs);
        _playlistService.ItemChanged += OnPlaylistItemChanged;
        _playlistService.PlaylistError += OnPlaylistError;
        
        RefreshProducts();
        RefreshMedia();
        RefreshPlaylists();
        Log("Auto Live Studio V1 đã khởi động.");
    }

    private void RefreshProducts()
    {
        _products.Clear();
        foreach (var item in _database.GetProducts())
        {
            if (_productFilter.Length > 0 && !item.Name.Contains(_productFilter, StringComparison.OrdinalIgnoreCase)) continue;
            _products.Add(item);
        }
    }

    private void ProductSearchBox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        _productFilter = ProductSearchBox.Text.Trim();
        RefreshProducts();
    }

    private void RefreshMedia()
    {
        _mediaItems.Clear();
        int missing = 0;
        foreach (var item in _database.GetMediaItems())
        {
            _mediaItems.Add(item);
            if (!File.Exists(item.FilePath)) missing++;
        }
        if (missing > 0) Log($"Cảnh báo: {missing} media trong thư viện không còn file trên máy (đã bị di chuyển hoặc xóa).");
    }

    private void RefreshPlaylists()
    {
        _playlists.Clear();
        foreach (var playlist in _database.GetPlaylists())
        {
            playlist.Items = _database.GetPlaylistItems(playlist.Id);
            _playlists.Add(playlist);
        }
    }

    private void Log(string message)
    {
        string line = $"[{DateTime.Now:HH:mm:ss}] {message}{Environment.NewLine}";
        LogBox.AppendText(line);
        LogBox.ScrollToEnd();
        try
        {
            string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AutoLiveStudio", "Logs");
            Directory.CreateDirectory(folder);
            File.AppendAllText(Path.Combine(folder, DateTime.Now.ToString("yyyyMMdd") + ".log"), line);
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Log file write failed: " + ex.Message); }
    }

    private void SetStatus(string text, bool connected)
    {
        StatusText.Text = text;
        StatusDot.Fill = connected ? Brushes.LimeGreen : Brushes.Orange;
    }

    private async void ConnectObs_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            await _obs.ConnectAsync(ObsUrlBox.Text.Trim(), ObsPasswordBox.Password);
            SetStatus("Đã kết nối OBS", true);
            Log("Kết nối OBS WebSocket thành công.");
            await _obs.RequestAsync("GetVersion");
            string inputName = ObsInputNameBox.Text.Trim();
            if (!await _obs.InputExistsAsync(inputName))
            {
                Log($"Cảnh báo: OBS chưa có Media Source tên '{inputName}'. Hãy tạo Media Source đúng tên này trong OBS.");
                MessageBox.Show($"OBS chưa có Media Source tên '{inputName}'. Hãy tạo Media Source đúng tên này trong OBS trước khi nạp video.", "Thiếu Media Source", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }
        catch (Exception ex)
        {
            SetStatus("Lỗi kết nối OBS", false);
            Log("Lỗi OBS: " + ex.Message);
            MessageBox.Show(ex.Message, "Không kết nối được OBS", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ChooseMedia_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = "Chọn video avatar", Filter = "Video MP4|*.mp4|Video files|*.mp4;*.mov;*.mkv;*.avi" };
        if (dialog.ShowDialog() == true)
        {
            _selectedMediaPath = dialog.FileName;
            SelectedMediaText.Text = _selectedMediaPath;
            Log("Đã chọn media: " + _selectedMediaPath);
        }
    }

    private async void LoadMedia_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!_obs.IsConnected) throw new InvalidOperationException("Hãy kết nối OBS trước.");
            if (string.IsNullOrWhiteSpace(_selectedMediaPath) || !File.Exists(_selectedMediaPath)) throw new FileNotFoundException("Hãy chọn một video tồn tại trên máy.");
            await _obs.SetMediaFileAsync(ObsInputNameBox.Text.Trim(), _selectedMediaPath);
            Log("Đã nạp video vào Media Source " + ObsInputNameBox.Text.Trim());
            MessageBox.Show("Đã nạp video vào OBS. Kiểm tra preview trước khi phát.", "Thành công", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex) { Log("Nạp media lỗi: " + ex.Message); MessageBox.Show(ex.Message, "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private async void StartLive_Click(object sender, RoutedEventArgs e)
    {
        if (_isStarting) return;
        try
        {
            _isStarting = true;
            if (!_obs.IsConnected) throw new InvalidOperationException("Chưa kết nối OBS.");
            if (string.IsNullOrWhiteSpace(_selectedMediaPath) || !File.Exists(_selectedMediaPath)) throw new FileNotFoundException("Chưa chọn video avatar hợp lệ.");
            await _obs.SetMediaFileAsync(ObsInputNameBox.Text.Trim(), _selectedMediaPath);
            await _obs.StartStreamAsync();
            SetStatus("Đang yêu cầu OBS phát live", true);
            Log("Đã gửi yêu cầu StartStream tới OBS. Hãy xác nhận trạng thái phát trên OBS.");
        }
        catch (Exception ex) { Log("Không thể bắt đầu live: " + ex.Message); MessageBox.Show(ex.Message, "Lỗi bắt đầu livestream", MessageBoxButton.OK, MessageBoxImage.Error); }
        finally { _isStarting = false; }
    }

    private async void StopLive_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!_obs.IsConnected) throw new InvalidOperationException("Chưa kết nối OBS.");
            await _obs.StopStreamAsync();
            SetStatus("Đã gửi yêu cầu dừng live", true);
            Log("Đã gửi yêu cầu StopStream tới OBS.");
        }
        catch (Exception ex) { Log("Dừng live lỗi: " + ex.Message); MessageBox.Show(ex.Message, "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void AddProduct_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(ProductNameBox.Text)) { MessageBox.Show("Nhập tên sản phẩm."); return; }
        if (!decimal.TryParse(ProductPriceBox.Text, out decimal price) || price < 0) { MessageBox.Show("Giá sản phẩm không hợp lệ."); return; }
        _database.SaveProduct(new Product { Id = _editingProductId, Name = ProductNameBox.Text.Trim(), Price = price, Description = ProductDescriptionBox.Text.Trim(), FrequentlyAskedQuestions = ProductFaqBox.Text.Trim() });
        RefreshProducts();
        _editingProductId = 0;
        ProductNameBox.Clear(); ProductPriceBox.Text = "0"; ProductDescriptionBox.Clear(); ProductFaqBox.Clear();
        Log("Đã lưu sản phẩm.");
    }

    private void EditProduct_Click(object sender, RoutedEventArgs e)
    {
        if (ProductsGrid.SelectedItem is not Product product) { MessageBox.Show("Chọn sản phẩm cần sửa."); return; }
        _editingProductId = product.Id;
        ProductNameBox.Text = product.Name;
        ProductPriceBox.Text = product.Price.ToString();
        ProductDescriptionBox.Text = product.Description;
        ProductFaqBox.Text = product.FrequentlyAskedQuestions;
        Log("Đang sửa sản phẩm: " + product.Name + ". Nhập nội dung mới rồi bấm 'Thêm sản phẩm' để lưu.");
    }

    private void DeleteProduct_Click(object sender, RoutedEventArgs e)
    {
        if (ProductsGrid.SelectedItem is not Product product) { MessageBox.Show("Chọn sản phẩm cần xóa."); return; }
        if (MessageBox.Show("Xóa sản phẩm này?", "Xác nhận", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        _database.DeleteProduct(product.Id); RefreshProducts(); Log("Đã xóa sản phẩm " + product.Name);
    }

    private void AddMedia_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = "Chọn video hoặc âm thanh", Filter = "Media files|*.mp4;*.mov;*.mkv;*.avi;*.mp3;*.wav;*.m4a" };
        if (dialog.ShowDialog() != true) return;
        _database.AddMedia(new MediaItem { Title = Path.GetFileNameWithoutExtension(dialog.FileName), FilePath = dialog.FileName, MediaType = Path.GetExtension(dialog.FileName).TrimStart('.').ToLowerInvariant() });
        RefreshMedia(); Log("Đã thêm media vào thư viện.");
    }

    private void RefreshMedia_Click(object sender, RoutedEventArgs e) => RefreshMedia();

    private void DeleteMedia_Click(object sender, RoutedEventArgs e)
    {
        if (MediaGrid.SelectedItem is not MediaItem media) { MessageBox.Show("Chọn media cần xóa khỏi thư viện."); return; }
        if (MessageBox.Show($"Xóa '{media.Title}' khỏi thư viện? File gốc trên máy sẽ KHÔNG bị xóa, nhưng media này cũng bị gỡ khỏi mọi danh sách phát.", "Xác nhận", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        _database.DeleteMedia(media.Id);
        RefreshMedia();
        RefreshPlaylists();
        Log("Đã xóa media khỏi thư viện: " + media.Title);
    }

    private void SaveScript_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(ScriptTitleBox.Text) || string.IsNullOrWhiteSpace(ScriptBodyBox.Text)) { MessageBox.Show("Nhập tiêu đề và nội dung kịch bản."); return; }
        _database.SaveScript(ScriptTitleBox.Text.Trim(), ScriptBodyBox.Text.Trim());
        Log("Đã lưu kịch bản: " + ScriptTitleBox.Text.Trim());
        MessageBox.Show("Đã lưu kịch bản vào database.");
    }

    // ====== PLAYLIST MANAGEMENT ======

    private void AddPlaylist_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(PlaylistNameBox.Text)) { MessageBox.Show("Nhập tên danh sách phát."); return; }
        
        var repeatMode = PlaylistRepeatModeBox.SelectedIndex switch
        {
            1 => PlaylistRepeatMode.RepeatOne,
            2 => PlaylistRepeatMode.RepeatAll,
            _ => PlaylistRepeatMode.NoRepeat
        };

        var playlist = new Playlist
        {
            Name = PlaylistNameBox.Text.Trim(),
            Description = PlaylistDescriptionBox.Text.Trim(),
            RepeatMode = repeatMode,
            CreatedAt = DateTime.Now,
            UpdatedAt = DateTime.Now
        };

        _database.SavePlaylist(playlist);
        RefreshPlaylists();
        PlaylistNameBox.Clear();
        PlaylistDescriptionBox.Clear();
        PlaylistRepeatModeBox.SelectedIndex = 0;
        Log("Đã tạo danh sách phát: " + playlist.Name);
        MessageBox.Show("Đã tạo danh sách phát thành công.");
    }

    private void DeletePlaylist_Click(object sender, RoutedEventArgs e)
    {
        if (PlaylistsGrid.SelectedItem is not Playlist playlist) { MessageBox.Show("Chọn danh sách phát cần xóa."); return; }
        if (MessageBox.Show($"Xóa danh sách phát '{playlist.Name}'?", "Xác nhận", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        
        _database.DeletePlaylist(playlist.Id);
        RefreshPlaylists();
        _currentPlaylistItems.Clear();
        Log("Đã xóa danh sách phát: " + playlist.Name);
    }

    private void PlaylistsGrid_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        _currentPlaylistItems.Clear();
        if (PlaylistsGrid.SelectedItem is Playlist playlist)
        {
            _selectedPlaylist = playlist;
            var items = _database.GetPlaylistItems(playlist.Id);
            foreach (var item in items)
            {
                item.Media = _database.GetMediaItems().FirstOrDefault(m => m.Id == item.MediaFileId);
                _currentPlaylistItems.Add(item);
            }
            Log($"Đã chọn danh sách: {playlist.Name}");
        }
    }

    private void AddPlaylistItem_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedPlaylist == null) { MessageBox.Show("Chọn danh sách phát trước."); return; }
        if (MediaGrid.SelectedItem is not MediaItem media) { MessageBox.Show("Chọn media từ thư viện."); return; }

        var maxOrder = _currentPlaylistItems.Count > 0 ? _currentPlaylistItems.Max(x => x.SequenceOrder) : -1;
        var item = new PlaylistItem
        {
            PlaylistId = _selectedPlaylist.Id,
            MediaFileId = media.Id,
            SequenceOrder = maxOrder + 1,
            CreatedAt = DateTime.Now,
            Media = media
        };

        _database.AddPlaylistItem(item);
        _currentPlaylistItems.Add(item);
        Log($"Đã thêm '{media.Title}' vào danh sách.");
    }

    private void RemovePlaylistItem_Click(object sender, RoutedEventArgs e)
    {
        if (PlaylistItemsListBox.SelectedItem is not PlaylistItem item) { MessageBox.Show("Chọn media cần xóa từ danh sách."); return; }
        
        _database.DeletePlaylistItem(item.Id);
        _currentPlaylistItems.Remove(item);
        Log($"Đã xóa media khỏi danh sách.");
    }

    private void MovePlaylistItemUp_Click(object sender, RoutedEventArgs e)
    {
        if (PlaylistItemsListBox.SelectedIndex <= 0) return;
        
        var item = _currentPlaylistItems[PlaylistItemsListBox.SelectedIndex];
        var prevItem = _currentPlaylistItems[PlaylistItemsListBox.SelectedIndex - 1];

        (item.SequenceOrder, prevItem.SequenceOrder) = (prevItem.SequenceOrder, item.SequenceOrder);
        
        _database.ReorderPlaylistItems(_selectedPlaylist!.Id, _currentPlaylistItems.ToList());
        
        _currentPlaylistItems.Move(PlaylistItemsListBox.SelectedIndex, PlaylistItemsListBox.SelectedIndex - 1);
        PlaylistItemsListBox.SelectedIndex--;
        Log("Đã di chuyển media lên.");
    }

    private void MovePlaylistItemDown_Click(object sender, RoutedEventArgs e)
    {
        if (PlaylistItemsListBox.SelectedIndex < 0 || PlaylistItemsListBox.SelectedIndex >= _currentPlaylistItems.Count - 1) return;
        
        var item = _currentPlaylistItems[PlaylistItemsListBox.SelectedIndex];
        var nextItem = _currentPlaylistItems[PlaylistItemsListBox.SelectedIndex + 1];

        (item.SequenceOrder, nextItem.SequenceOrder) = (nextItem.SequenceOrder, item.SequenceOrder);
        
        _database.ReorderPlaylistItems(_selectedPlaylist!.Id, _currentPlaylistItems.ToList());
        
        _currentPlaylistItems.Move(PlaylistItemsListBox.SelectedIndex, PlaylistItemsListBox.SelectedIndex + 1);
        PlaylistItemsListBox.SelectedIndex++;
        Log("Đã di chuyển media xuống.");
    }

    // ====== PLAYLIST PLAYBACK ======

    private async void StartPlaylist_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_selectedPlaylist == null) { MessageBox.Show("Chọn danh sách phát trước."); return; }
            if (!_obs.IsConnected) { MessageBox.Show("Kết nối OBS trước."); return; }
            if (_selectedPlaylist.Items.Count == 0) { MessageBox.Show("Danh sách phát không có media."); return; }

            await _playlistService!.StartPlaylistAsync(_selectedPlaylist.Id, ObsInputNameBox.Text.Trim());
            PlaylistStatusText.Text = $"Đang phát: {_selectedPlaylist.Items[0].Media?.Title ?? "Video 1"}";
            Log($"Bắt đầu phát danh sách: {_selectedPlaylist.Name}");
        }
        catch (Exception ex)
        {
            Log($"Lỗi phát playlist: {ex.Message}");
            MessageBox.Show(ex.Message, "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void PausePlaylist_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_playlistService == null || !_playlistService.IsPlaying) return;

            if (_playlistService.IsPaused)
            {
                await _playlistService.ResumePlaylistAsync();
                PausePlaylistButton.Content = "⏸ Tạm dừng";
                PlaylistStatusText.Text = "Đang phát";
                Log("Tiếp tục phát danh sách.");
            }
            else
            {
                await _playlistService.PausePlaylistAsync();
                PausePlaylistButton.Content = "▶ Tiếp tục";
                PlaylistStatusText.Text = "Tạm dừng";
                Log("Tạm dừng danh sách phát.");
            }
        }
        catch (Exception ex)
        {
            Log($"Lỗi tạm dừng/tiếp tục: {ex.Message}");
        }
    }

    private async void StopPlaylist_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_playlistService == null) return;
            
            await _playlistService.StopPlaylistAsync();
            PausePlaylistButton.Content = "⏸ Tạm dừng";
            PlaylistStatusText.Text = "Chưa phát";
            Log("Dừng danh sách phát.");
        }
        catch (Exception ex)
        {
            Log($"Lỗi dừng: {ex.Message}");
        }
    }

    private async void NextPlaylistItem_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_playlistService == null || _playlistService.CurrentPlaylist == null) return;
            
            await _playlistService.NextItemAsync(ObsInputNameBox.Text.Trim());
            Log("Chuyển sang video tiếp theo.");
        }
        catch (Exception ex)
        {
            Log($"Lỗi chuyển video tiếp theo: {ex.Message}");
        }
    }

    private async void PreviousPlaylistItem_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_playlistService == null || _playlistService.CurrentPlaylist == null) return;
            
            await _playlistService.PreviousItemAsync(ObsInputNameBox.Text.Trim());
            Log("Chuyển sang video trước.");
        }
        catch (Exception ex)
        {
            Log($"Lỗi chuyển video trước: {ex.Message}");
        }
    }

    private void OnPlaylistItemChanged(object? sender, PlaylistItemChangedEventArgs e)
    {
        Dispatcher.Invoke(() =>
        {
            PlaylistStatusText.Text = $"Đang phát: {e.MediaTitle}";
            Log(e.Message);
        });
    }

    private void OnPlaylistError(object? sender, PlaylistErrorEventArgs e)
    {
        Dispatcher.Invoke(() =>
        {
            PlaylistStatusText.Text = "Lỗi phát";
            Log($"❌ Lỗi Playlist ID {e.PlaylistId}, Item {e.ItemIndex}: {e.ErrorMessage}");
            MessageBox.Show(e.ErrorMessage, "Lỗi Danh Sách Phát", MessageBoxButton.OK, MessageBoxImage.Error);
        });
    }

    protected override async void OnClosed(EventArgs e)
    {
        _playlistService?.Dispose();
        await _obs.DisposeAsync();
        base.OnClosed(e);
    }
}
