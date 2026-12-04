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
    private string? _productStatusFilter;
    private long? _liveSessionId;
    private readonly ObservableCollection<ScriptDocument> _scripts = new();
    private readonly ObservableCollection<ScriptSegment> _segments = new();
    private ScriptDocument? _selectedScript;
    private long _editingSegmentId;

    public MainWindow()
    {
        InitializeComponent();
        ProductsGrid.ItemsSource = _products;
        MediaGrid.ItemsSource = _mediaItems;
        PlaylistsGrid.ItemsSource = _playlists;
        PlaylistItemsListBox.ItemsSource = _currentPlaylistItems;
        ScriptsListBox.ItemsSource = _scripts;
        SegmentsListBox.ItemsSource = _segments;
        ScriptProductBox.ItemsSource = _products;

        // Restore non-secret OBS settings saved in AppSettings (G3-08).
        // The WebSocket password is never persisted.
        string? savedObsUrl = _database.GetSetting("ObsUrl");
        if (!string.IsNullOrWhiteSpace(savedObsUrl)) ObsUrlBox.Text = savedObsUrl;
        string? savedInput = _database.GetSetting("ObsInputName");
        if (!string.IsNullOrWhiteSpace(savedInput)) ObsInputNameBox.Text = savedInput;

        // Sync the Settings tab with the same saved values (G2-16).
        SettingsObsUrlBox.Text = ObsUrlBox.Text;
        SettingsObsInputBox.Text = ObsInputNameBox.Text;
        string? savedFallback = _database.GetSetting("FallbackMediaPath");
        if (!string.IsNullOrWhiteSpace(savedFallback)) FallbackMediaBox.Text = savedFallback;
        DbPathText.Text = _database.DbPath;

        // Initialize PlaylistService
        _playlistService = new PlaylistService(_database, _obs);
        _playlistService.FallbackMediaPath = string.IsNullOrWhiteSpace(savedFallback) ? null : savedFallback;
        _playlistService.ItemChanged += OnPlaylistItemChanged;
        _playlistService.PlaylistError += OnPlaylistError;
        StartStreamStatusMonitor();

        RefreshProducts();
        RefreshMedia();
        RefreshPlaylists();
        RefreshScripts();
        Log("Auto Live Studio V1 đã khởi động.");
    }

    private void RefreshProducts()
    {
        _products.Clear();
        foreach (var item in _database.GetProducts(_productStatusFilter))
        {
            if (_productFilter.Length > 0
                && !item.Name.Contains(_productFilter, StringComparison.OrdinalIgnoreCase)
                && !item.Sku.Contains(_productFilter, StringComparison.OrdinalIgnoreCase)) continue;
            _products.Add(item);
        }
    }

    private void ProductSearchBox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        _productFilter = ProductSearchBox.Text.Trim();
        RefreshProducts();
    }

    private void ProductStatusFilterBox_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        _productStatusFilter = ProductStatusFilterBox.SelectedIndex switch
        {
            1 => ProductStatus.Active,
            2 => ProductStatus.Inactive,
            _ => null
        };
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
        try { _database.AddSystemLog(message); }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine("System log DB write failed: " + ex.Message); }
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
            _database.SetSetting("ObsUrl", ObsUrlBox.Text.Trim());
            _database.SetSetting("ObsInputName", ObsInputNameBox.Text.Trim());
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
            _liveSessionId = _database.StartLiveSession(ObsInputNameBox.Text.Trim(), _selectedMediaPath);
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
            if (_liveSessionId is long sessionId) { _database.EndLiveSession(sessionId); _liveSessionId = null; }
            SetStatus("Đã gửi yêu cầu dừng live", true);
            Log("Đã gửi yêu cầu StopStream tới OBS.");
        }
        catch (Exception ex) { Log("Dừng live lỗi: " + ex.Message); MessageBox.Show(ex.Message, "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void AddProduct_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(ProductNameBox.Text)) { MessageBox.Show("Nhập tên sản phẩm."); return; }
        if (!decimal.TryParse(ProductPriceBox.Text, out decimal price) || price < 0) { MessageBox.Show("Giá sản phẩm không hợp lệ."); return; }
        if (!decimal.TryParse(ProductSalePriceBox.Text, out decimal salePrice) || salePrice < 0) { MessageBox.Show("Giá khuyến mãi không hợp lệ."); return; }
        try
        {
            _database.SaveProduct(new Product
            {
                Id = _editingProductId,
                Sku = ProductSkuBox.Text.Trim(),
                Name = ProductNameBox.Text.Trim(),
                Price = price,
                SalePrice = salePrice,
                Description = ProductDescriptionBox.Text.Trim(),
                Highlights = ProductHighlightsBox.Text.Trim(),
                Variants = ProductVariantsBox.Text.Trim(),
                FrequentlyAskedQuestions = ProductFaqBox.Text.Trim(),
                ImagePath = ProductImagePathBox.Text.Trim(),
                VideoPath = ProductVideoPathBox.Text.Trim(),
                ProductUrl = ProductUrlBox.Text.Trim(),
                Status = ProductStatusBox.SelectedIndex == 1 ? ProductStatus.Inactive : ProductStatus.Active
            });
        }
        catch (InvalidOperationException ex) { MessageBox.Show(ex.Message, "Mã sản phẩm trùng", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
        RefreshProducts();
        ClearProductForm();
        Log("Đã lưu sản phẩm.");
    }

    private void ClearProductForm()
    {
        _editingProductId = 0;
        ProductSkuBox.Clear(); ProductNameBox.Clear(); ProductPriceBox.Text = "0"; ProductSalePriceBox.Text = "0";
        ProductDescriptionBox.Clear(); ProductHighlightsBox.Clear(); ProductVariantsBox.Clear(); ProductFaqBox.Clear();
        ProductImagePathBox.Clear(); ProductVideoPathBox.Clear(); ProductUrlBox.Clear();
        ProductStatusBox.SelectedIndex = 0;
    }

    private void ClearProductForm_Click(object sender, RoutedEventArgs e) => ClearProductForm();

    private void EditProduct_Click(object sender, RoutedEventArgs e)
    {
        if (ProductsGrid.SelectedItem is not Product product) { MessageBox.Show("Chọn sản phẩm cần sửa."); return; }
        _editingProductId = product.Id;
        ProductSkuBox.Text = product.Sku;
        ProductNameBox.Text = product.Name;
        ProductPriceBox.Text = product.Price.ToString();
        ProductSalePriceBox.Text = product.SalePrice.ToString();
        ProductDescriptionBox.Text = product.Description;
        ProductHighlightsBox.Text = product.Highlights;
        ProductVariantsBox.Text = product.Variants;
        ProductFaqBox.Text = product.FrequentlyAskedQuestions;
        ProductImagePathBox.Text = product.ImagePath;
        ProductVideoPathBox.Text = product.VideoPath;
        ProductUrlBox.Text = product.ProductUrl;
        ProductStatusBox.SelectedIndex = product.Status == ProductStatus.Inactive ? 1 : 0;
        Log("Đang sửa sản phẩm: " + product.Name + ". Nhập nội dung mới rồi bấm 'Thêm / Lưu sản phẩm' để lưu.");
    }

    private void ChooseProductImage_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = "Chọn ảnh sản phẩm", Filter = "Ảnh|*.jpg;*.jpeg;*.png;*.webp;*.bmp" };
        if (dialog.ShowDialog() == true) ProductImagePathBox.Text = dialog.FileName;
    }

    private void ChooseProductVideo_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = "Chọn video sản phẩm", Filter = "Video|*.mp4;*.mov;*.mkv;*.avi" };
        if (dialog.ShowDialog() == true) ProductVideoPathBox.Text = dialog.FileName;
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

    private void AddImageMedia_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = "Chọn ảnh", Filter = "Ảnh|*.jpg;*.jpeg;*.png;*.webp;*.bmp" };
        if (dialog.ShowDialog() != true) return;
        _database.AddMedia(new MediaItem { Title = Path.GetFileNameWithoutExtension(dialog.FileName), FilePath = dialog.FileName, MediaType = "image" });
        RefreshMedia(); Log("Đã thêm ảnh vào thư viện.");
    }

    private MediaItem? SelectedMediaItem => MediaGrid.SelectedItem as MediaItem;

    private void PreviewMedia_Click(object sender, RoutedEventArgs e)
    {
        if (SelectedMediaItem is not MediaItem media) { MessageBox.Show("Chọn media cần xem trước."); return; }
        if (!File.Exists(media.FilePath)) { MessageBox.Show("File media không còn tồn tại: " + media.FilePath, "Mất file", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
        MediaPreviewText.Text = media.Title + " — " + media.FilePath;
        if (media.MediaType == "image")
        {
            MediaPreviewPlayer.Stop();
            MediaPreviewPlayer.Source = null;
            MediaPreviewImage.Source = new System.Windows.Media.Imaging.BitmapImage(new Uri(media.FilePath));
        }
        else
        {
            MediaPreviewImage.Source = null;
            MediaPreviewPlayer.Source = new Uri(media.FilePath);
            MediaPreviewPlayer.Play();
        }
        Log("Đang xem trước media: " + media.Title);
    }

    private void StopPreviewMedia_Click(object sender, RoutedEventArgs e)
    {
        MediaPreviewPlayer.Stop();
        MediaPreviewPlayer.Source = null;
        MediaPreviewImage.Source = null;
        MediaPreviewText.Text = "Chưa xem trước media nào";
    }

    private void MediaPreviewPlayer_MediaOpened(object sender, RoutedEventArgs e)
    {
        // Persist the real duration the first time a file is previewed (G5-14).
        if (SelectedMediaItem is MediaItem media && MediaPreviewPlayer.NaturalDuration.HasTimeSpan)
        {
            double seconds = MediaPreviewPlayer.NaturalDuration.TimeSpan.TotalSeconds;
            if (seconds > 0 && media.DurationSeconds != seconds)
            {
                _database.UpdateMediaDuration(media.Id, seconds);
                RefreshMedia();
            }
        }
    }

    private void BackupDatabase_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog { Title = "Sao lưu database", Filter = "SQLite database|*.db", FileName = "autolive-backup-" + DateTime.Now.ToString("yyyyMMdd-HHmm") + ".db" };
        if (dialog.ShowDialog() != true) return;
        try { _database.BackupDatabase(dialog.FileName); Log("Đã sao lưu database: " + dialog.FileName); MessageBox.Show("Đã sao lưu database."); }
        catch (Exception ex) { Log("Sao lưu lỗi: " + ex.Message); MessageBox.Show(ex.Message, "Lỗi sao lưu", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private void RestoreDatabase_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = "Chọn file backup để khôi phục", Filter = "SQLite database|*.db" };
        if (dialog.ShowDialog() != true) return;
        if (MessageBox.Show("Khôi phục sẽ THAY database hiện tại bằng file backup. Tiếp tục?", "Xác nhận khôi phục", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
        try
        {
            _database.RestoreDatabase(dialog.FileName);
            RefreshProducts(); RefreshMedia(); RefreshPlaylists(); RefreshScripts();
            Log("Đã khôi phục database từ: " + dialog.FileName);
            MessageBox.Show("Đã khôi phục database.");
        }
        catch (Exception ex) { Log("Khôi phục lỗi: " + ex.Message); MessageBox.Show(ex.Message, "Lỗi khôi phục", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    // ====== SETTINGS TAB (G2-16, G6, G9-07) ======

    private System.Windows.Threading.DispatcherTimer? _streamStatusTimer;
    private bool _streamStatusWasConnected;

    private void StartStreamStatusMonitor()
    {
        if (_streamStatusTimer != null) return;
        _streamStatusTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        _streamStatusTimer.Tick += async (_, _) =>
        {
            if (!_obs.IsConnected)
            {
                if (_streamStatusWasConnected)
                {
                    _streamStatusWasConnected = false;
                    SetStatus("Mất kết nối OBS", false);
                    StreamStatusText.Text = "Trạng thái stream: mất kết nối OBS";
                    Log("Cảnh báo: mất kết nối OBS (OBS bị đóng hoặc WebSocket ngắt).");
                }
                return;
            }
            _streamStatusWasConnected = true;
            try
            {
                bool live = await _obs.GetStreamStatusAsync();
                StreamStatusText.Text = live ? "Trạng thái stream: ĐANG PHÁT (theo OBS)" : "Trạng thái stream: chưa phát";
            }
            catch (Exception ex)
            {
                StreamStatusText.Text = "Trạng thái stream: lỗi kiểm tra — " + ex.Message;
            }
        };
        _streamStatusTimer.Start();
    }

    private void ChooseFallbackMedia_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = "Chọn video dự phòng", Filter = "Video|*.mp4;*.mov;*.mkv;*.avi" };
        if (dialog.ShowDialog() == true) FallbackMediaBox.Text = dialog.FileName;
    }

    private void SaveSettings_Click(object sender, RoutedEventArgs e)
    {
        string url = SettingsObsUrlBox.Text.Trim();
        string input = SettingsObsInputBox.Text.Trim();
        string fallback = FallbackMediaBox.Text.Trim();
        _database.SetSetting("ObsUrl", url);
        _database.SetSetting("ObsInputName", input);
        _database.SetSetting("FallbackMediaPath", fallback);
        ObsUrlBox.Text = url;
        ObsInputNameBox.Text = input;
        if (_playlistService != null) _playlistService.FallbackMediaPath = string.IsNullOrEmpty(fallback) ? null : fallback;
        Log("Đã lưu cấu hình.");
        MessageBox.Show("Đã lưu cấu hình.");
    }

    private async void CheckStreamStatus_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!_obs.IsConnected) throw new InvalidOperationException("Chưa kết nối OBS.");
            bool live = await _obs.GetStreamStatusAsync();
            StreamStatusText.Text = live ? "Trạng thái stream: ĐANG PHÁT (theo OBS)" : "Trạng thái stream: chưa phát";
            Log("Kiểm tra trạng thái stream: " + (live ? "đang phát" : "chưa phát"));
        }
        catch (Exception ex) { StreamStatusText.Text = "Trạng thái stream: lỗi — " + ex.Message; Log("Lỗi kiểm tra stream: " + ex.Message); }
    }

    private async void ListScenes_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!_obs.IsConnected) throw new InvalidOperationException("Chưa kết nối OBS.");
            var scenes = await _obs.GetSceneListAsync();
            string current = await _obs.GetCurrentProgramSceneAsync();
            string text = "Scene trong OBS: " + (scenes.Count == 0 ? "(không có)" : string.Join(", ", scenes))
                + Environment.NewLine + "Scene đang phát: " + (string.IsNullOrEmpty(current) ? "(không rõ)" : current);
            if (!scenes.Contains("AutoLiveScene")) text += Environment.NewLine + "Cảnh báo: chưa có Scene tên 'AutoLiveScene' theo checklist G6-03.";
            SceneListText.Text = text;
            Log("Đã lấy danh sách Scene OBS (" + scenes.Count + " scene).");
        }
        catch (Exception ex) { SceneListText.Text = "Lỗi: " + ex.Message; Log("Lỗi lấy Scene: " + ex.Message); }
    }

    // ====== SCRIPT DOCUMENTS + SEGMENTS (G5) ======

    private void RefreshScripts()
    {
        _scripts.Clear();
        foreach (var script in _database.GetScripts()) _scripts.Add(script);
    }

    private void RefreshScripts_Click(object sender, RoutedEventArgs e) => RefreshScripts();

    private void RefreshSegments()
    {
        _segments.Clear();
        if (_selectedScript != null)
            foreach (var segment in _database.GetScriptSegments(_selectedScript.Id)) _segments.Add(segment);
        UpdateScriptPreview();
    }

    private void UpdateScriptPreview()
    {
        if (_selectedScript == null) { ScriptPreviewBox.Text = ""; return; }
        var lines = new List<string>();
        if (!string.IsNullOrWhiteSpace(_selectedScript.Body)) lines.Add(_selectedScript.Body);
        foreach (var segment in _segments)
        {
            lines.Add("");
            lines.Add($"[{segment.SequenceOrder + 1}] {segment.Title}" + (segment.DurationSeconds > 0 ? $" ({segment.DurationSeconds}s)" : ""));
            lines.Add(segment.Body);
        }
        ScriptPreviewBox.Text = string.Join(Environment.NewLine, lines);
    }

    private void SaveScriptDoc_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(ScriptDocTitleBox.Text)) { MessageBox.Show("Nhập tiêu đề kịch bản."); return; }
        var script = _selectedScript ?? new ScriptDocument();
        script.Title = ScriptDocTitleBox.Text.Trim();
        script.Body = ScriptDocBodyBox.Text.Trim();
        script.ProductId = (ScriptProductBox.SelectedItem as Product)?.Id;
        script.Status = ScriptStatusBox.SelectedIndex == 1 ? ScriptStatus.Approved : ScriptStatus.Draft;
        _database.SaveScript(script);
        _selectedScript = script;
        RefreshScripts();
        ScriptsListBox.SelectedItem = _scripts.FirstOrDefault(s => s.Id == script.Id);
        Log("Đã lưu kịch bản: " + script.Title);
    }

    private void NewScriptDoc_Click(object sender, RoutedEventArgs e)
    {
        _selectedScript = null;
        _editingSegmentId = 0;
        ScriptsListBox.SelectedItem = null;
        ScriptDocTitleBox.Clear(); ScriptDocBodyBox.Clear();
        ScriptProductBox.SelectedItem = null; ScriptStatusBox.SelectedIndex = 0;
        SegmentTitleBox.Clear(); SegmentBodyBox.Clear(); SegmentDurationBox.Text = "0";
        _segments.Clear();
        UpdateScriptPreview();
    }

    private void DeleteScriptDoc_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedScript == null) { MessageBox.Show("Chọn kịch bản cần xóa."); return; }
        if (MessageBox.Show($"Xóa kịch bản '{_selectedScript.Title}' và toàn bộ đoạn của nó?", "Xác nhận", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        _database.DeleteScript(_selectedScript.Id);
        Log("Đã xóa kịch bản: " + _selectedScript.Title);
        NewScriptDoc_Click(sender, e);
        RefreshScripts();
    }

    private void ScriptsListBox_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (ScriptsListBox.SelectedItem is not ScriptDocument script) return;
        _selectedScript = script;
        _editingSegmentId = 0;
        ScriptDocTitleBox.Text = script.Title;
        ScriptDocBodyBox.Text = script.Body;
        ScriptProductBox.SelectedItem = _products.FirstOrDefault(p => p.Id == script.ProductId);
        ScriptStatusBox.SelectedIndex = script.Status == ScriptStatus.Approved ? 1 : 0;
        RefreshSegments();
    }

    private void SaveSegment_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedScript == null) { MessageBox.Show("Lưu hoặc chọn một kịch bản trước."); return; }
        if (string.IsNullOrWhiteSpace(SegmentTitleBox.Text)) { MessageBox.Show("Nhập tiêu đề đoạn."); return; }
        if (!int.TryParse(SegmentDurationBox.Text, out int duration) || duration < 0) { MessageBox.Show("Thời lượng đoạn không hợp lệ."); return; }
        var segment = new ScriptSegment
        {
            Id = _editingSegmentId,
            ScriptId = _selectedScript.Id,
            Title = SegmentTitleBox.Text.Trim(),
            Body = SegmentBodyBox.Text.Trim(),
            DurationSeconds = duration,
            SequenceOrder = _editingSegmentId == 0 ? _segments.Count : (_segments.FirstOrDefault(s => s.Id == _editingSegmentId)?.SequenceOrder ?? _segments.Count)
        };
        _database.SaveScriptSegment(segment);
        _editingSegmentId = 0;
        SegmentTitleBox.Clear(); SegmentBodyBox.Clear(); SegmentDurationBox.Text = "0";
        RefreshSegments();
        Log("Đã lưu đoạn kịch bản: " + segment.Title);
    }

    private void DeleteSegment_Click(object sender, RoutedEventArgs e)
    {
        if (SegmentsListBox.SelectedItem is not ScriptSegment segment) { MessageBox.Show("Chọn đoạn cần xóa."); return; }
        _database.DeleteScriptSegment(segment.Id);
        _editingSegmentId = 0;
        RefreshSegments();
        Log("Đã xóa đoạn: " + segment.Title);
    }

    private void SegmentsListBox_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (SegmentsListBox.SelectedItem is not ScriptSegment segment) return;
        _editingSegmentId = segment.Id;
        SegmentTitleBox.Text = segment.Title;
        SegmentBodyBox.Text = segment.Body;
        SegmentDurationBox.Text = segment.DurationSeconds.ToString();
    }

    private void MoveSegmentUp_Click(object sender, RoutedEventArgs e) => MoveSegment(-1);
    private void MoveSegmentDown_Click(object sender, RoutedEventArgs e) => MoveSegment(1);

    private void MoveSegment(int delta)
    {
        int index = SegmentsListBox.SelectedIndex;
        int target = index + delta;
        if (index < 0 || target < 0 || target >= _segments.Count) return;
        (_segments[index].SequenceOrder, _segments[target].SequenceOrder) = (_segments[target].SequenceOrder, _segments[index].SequenceOrder);
        _database.ReorderScriptSegments(_segments.ToList());
        _segments.Move(index, target);
        SegmentsListBox.SelectedIndex = target;
        UpdateScriptPreview();
    }

    private void SaveScript_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(ScriptTitleBox.Text) || string.IsNullOrWhiteSpace(ScriptBodyBox.Text)) { MessageBox.Show("Nhập tiêu đề và nội dung kịch bản."); return; }
        _database.SaveScript(ScriptTitleBox.Text.Trim(), ScriptBodyBox.Text.Trim());
        RefreshScripts();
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
