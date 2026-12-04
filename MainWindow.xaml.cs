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
    private readonly ObservableCollection<Order> _orders = new();
    private readonly ObservableCollection<ChatMessage> _chatMessages = new();
    private readonly ObservableCollection<AiJob> _aiJobs = new();
    private readonly TtsService _tts = new();
    private readonly VideoComposeService _compose = new();
    private readonly CommentAssistantService _commentAssistant = new();
    private readonly LipSyncService _lipSync = new();
    private readonly CommentFilterService _commentFilter = new();
    private List<FilteredComment> _filteredComments = new();
    private readonly LiveCommentService _liveComments = new();
    private readonly ReplyPipelineService _replyPipeline = new();
    private readonly ObservableCollection<string> _liveFeed = new();
    private readonly Queue<string> _speechQueue = new();
    private bool _speechLoopRunning;
    private long _editingOrderId;
    private long _selectedChatId;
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
        OrdersGrid.ItemsSource = _orders;
        ChatListBox.ItemsSource = _chatMessages;
        AiJobsListBox.ItemsSource = _aiJobs;
        TtsScriptBox.ItemsSource = _scripts;
        ComposeVisualBox.ItemsSource = _mediaItems;
        ComposeAudioBox.ItemsSource = _mediaItems;
        OrderProductBox.ItemsSource = _products;
        AvatarProductBox.ItemsSource = _products;
        TikTokProductBox.ItemsSource = _products;
        ShopeeProductBox.ItemsSource = _products;
        LiveFeedListBox.ItemsSource = _liveFeed;
        LiveArchiveListBox.ItemsSource = _chatMessages;
        LivePinnedProductBox.ItemsSource = _products;
        LiveProductsGrid.ItemsSource = _products;
        LiveInsertBox.ItemsSource = _mediaItems;
        _liveComments.CommentReceived += comment => Dispatcher.Invoke(() => OnLiveCommentReceived(comment));
        _liveComments.StatusChanged += message => Dispatcher.Invoke(() => { LiveStatusText.Text = "Trạng thái: " + message; Log("Live comment: " + message); });
        _liveComments.ErrorOccurred += message => Dispatcher.Invoke(() => { LiveStatusText.Text = "Trạng thái: LỖI — " + message; Log("Live comment lỗi: " + message); });
        Closed += (_, _) => _liveComments.Dispose();
        foreach (string voice in _tts.GetInstalledVoiceNames()) TtsVoiceBox.Items.Add(voice);
        if (TtsVoiceBox.Items.Count > 0) TtsVoiceBox.SelectedIndex = 0;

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
        string? savedFfmpeg = _database.GetSetting("FfmpegPath");
        if (!string.IsNullOrWhiteSpace(savedFfmpeg)) FfmpegPathBox.Text = savedFfmpeg;
        AutoReconnectBox.IsChecked = _database.GetSetting("AutoReconnect") == "1";
        DbPathText.Text = _database.DbPath;

        // Avatar lip-sync tool paths + comment block list (non-secret settings).
        string? savedLipDir = _database.GetSetting("LipSync.ToolDir");
        if (!string.IsNullOrWhiteSpace(savedLipDir)) LipSyncToolDirBox.Text = savedLipDir;
        string? savedLipPython = _database.GetSetting("LipSync.Python");
        if (!string.IsNullOrWhiteSpace(savedLipPython)) LipSyncPythonBox.Text = savedLipPython;
        string? savedBlockWords = _database.GetSetting("CommentBlockWords");
        if (!string.IsNullOrWhiteSpace(savedBlockWords)) BlockWordsBox.Text = savedBlockWords;
        string? savedCategory = _database.GetSetting("TikTok.CategoryId");
        if (!string.IsNullOrWhiteSpace(savedCategory)) TikTokCategoryBox.Text = savedCategory;
        string? savedWarehouse = _database.GetSetting("TikTok.WarehouseId");
        if (!string.IsNullOrWhiteSpace(savedWarehouse)) TikTokWarehouseBox.Text = savedWarehouse;

        // Live comment reader settings (sign key decrypted in memory only).
        string? savedLiveUser = _database.GetSetting("LiveComment.Username");
        if (!string.IsNullOrWhiteSpace(savedLiveUser)) LiveUsernameBox.Text = savedLiveUser;
        LiveSignKeyBox.Password = TikTokCredentialStore.UnprotectValue(_database.GetSetting("LiveComment.SignApiKey"));
        string? savedLivePython = _database.GetSetting("LiveComment.Python");
        if (!string.IsNullOrWhiteSpace(savedLivePython)) LivePythonBox.Text = savedLivePython;

        // TikTok Shop credentials: decrypted in memory only, never logged.
        var savedTikTok = TikTokCredentialStore.Load(_database);
        TikTokAppKeyBox.Text = savedTikTok.AppKey;
        TikTokAppSecretBox.Password = savedTikTok.AppSecret;
        TikTokAccessTokenBox.Password = savedTikTok.AccessToken;
        TikTokRefreshTokenBox.Password = savedTikTok.RefreshToken;
        TikTokShopCipherBox.Text = savedTikTok.ShopCipher;

        // Shopee credentials: decrypted in memory only, never logged.
        var savedShopee = ShopeeCredentialStore.Load(_database);
        if (savedShopee.PartnerId > 0) ShopeePartnerIdBox.Text = savedShopee.PartnerId.ToString();
        ShopeePartnerKeyBox.Password = savedShopee.PartnerKey;
        if (savedShopee.ShopId > 0) ShopeeShopIdBox.Text = savedShopee.ShopId.ToString();
        ShopeeAccessTokenBox.Password = savedShopee.AccessToken;
        ShopeeRefreshTokenBox.Password = savedShopee.RefreshToken;
        string? savedShopeeCategory = _database.GetSetting("Shopee.CategoryId");
        if (!string.IsNullOrWhiteSpace(savedShopeeCategory)) ShopeeCategoryBox.Text = savedShopeeCategory;
        string? savedShopeeLogistic = _database.GetSetting("Shopee.LogisticId");
        if (!string.IsNullOrWhiteSpace(savedShopeeLogistic)) ShopeeLogisticBox.Text = savedShopeeLogistic;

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
        RefreshOrders();
        RefreshChatMessages();
        RefreshAiJobs();
        Log("Auto Live Studio V2 đã khởi động.");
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

    // ====== V2: AI / TTS / COMPOSE ======

    private void RefreshAiJobs()
    {
        _aiJobs.Clear();
        foreach (var job in _database.GetAiJobs()) _aiJobs.Add(job);
    }

    private void RefreshAiJobs_Click(object sender, RoutedEventArgs e) => RefreshAiJobs();

    private string AppDataFolder(string subfolder)
    {
        string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AutoLiveStudio", subfolder);
        Directory.CreateDirectory(folder);
        return folder;
    }

    private async void GenerateTts_Click(object sender, RoutedEventArgs e)
    {
        if (TtsScriptBox.SelectedItem is not ScriptDocument script) { MessageBox.Show("Chọn kịch bản để tạo giọng đọc."); return; }
        if (!int.TryParse(TtsRateBox.Text, out int rate)) { MessageBox.Show("Tốc độ phải là số từ -10 đến 10."); return; }
        if (!int.TryParse(TtsVolumeBox.Text, out int volume)) { MessageBox.Show("Âm lượng phải là số từ 0 đến 100."); return; }

        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(script.Body)) parts.Add(script.Body);
        foreach (var segment in _database.GetScriptSegments(script.Id)) parts.Add(segment.Body);
        string text = string.Join(Environment.NewLine, parts.Where(p => !string.IsNullOrWhiteSpace(p)));
        if (string.IsNullOrWhiteSpace(text)) { MessageBox.Show("Kịch bản chưa có nội dung (tóm tắt hoặc đoạn)."); return; }

        string voice = TtsVoiceBox.SelectedItem as string ?? "";
        string output = Path.Combine(AppDataFolder("Audio"), $"TTS_{script.Id}_{DateTime.Now:yyyyMMddHHmmss}.wav");
        long jobId = _database.CreateAiJob("TTS", script.Title);
        RefreshAiJobs();
        Log("Đang tạo giọng đọc cho kịch bản: " + script.Title);
        try
        {
            await Task.Run(() => _tts.SynthesizeToWaveFile(text, output, voice, rate, volume));
            _database.CompleteAiJob(jobId, output);
            _database.AddMedia(new MediaItem { Title = "Giọng đọc — " + script.Title, FilePath = output, MediaType = "audio" });
            RefreshMedia();
            Log("Đã tạo giọng đọc: " + output);
            MessageBox.Show("Đã tạo file giọng đọc và thêm vào Thư viện media.");
        }
        catch (Exception ex)
        {
            _database.FailAiJob(jobId, ex.Message);
            Log("Tạo giọng đọc lỗi: " + ex.Message);
            MessageBox.Show(ex.Message, "Lỗi TTS", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        RefreshAiJobs();
    }

    private async void ComposeVideo_Click(object sender, RoutedEventArgs e)
    {
        if (ComposeVisualBox.SelectedItem is not MediaItem visual) { MessageBox.Show("Chọn hình/video nền trong thư viện."); return; }
        if (ComposeAudioBox.SelectedItem is not MediaItem audio) { MessageBox.Show("Chọn file âm thanh trong thư viện."); return; }
        string? ffmpeg = _compose.ResolveFfmpegPath(FfmpegPathBox.Text.Trim());
        if (ffmpeg == null) { MessageBox.Show("Không tìm thấy ffmpeg. Cài ffmpeg vào PATH hoặc đặt đường dẫn ffmpeg.exe ở tab Cấu hình.", "Thiếu ffmpeg", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
        string name = string.IsNullOrWhiteSpace(ComposeNameBox.Text) ? "AvatarVideo" : ComposeNameBox.Text.Trim();
        foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
        string output = Path.Combine(AppDataFolder("Videos"), name + "_" + DateTime.Now.ToString("yyyyMMddHHmmss") + ".mp4");
        long jobId = _database.CreateAiJob("Compose", name);
        RefreshAiJobs();
        Log("Đang ghép video avatar: " + name);
        try
        {
            await Task.Run(() => _compose.Compose(ffmpeg, visual.FilePath, audio.FilePath, output));
            _database.CompleteAiJob(jobId, output);
            _database.AddMedia(new MediaItem { Title = name, FilePath = output, MediaType = "video" });
            RefreshMedia();
            Log("Đã ghép video avatar: " + output);
            MessageBox.Show("Đã ghép video và thêm vào Thư viện media.");
        }
        catch (Exception ex)
        {
            _database.FailAiJob(jobId, ex.Message);
            Log("Ghép video lỗi: " + ex.Message);
            MessageBox.Show(ex.Message, "Lỗi ghép video", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        RefreshAiJobs();
    }

    // ====== V2: AVATAR PIPELINE (PRODUCT -> SCRIPT -> TTS -> LIP-SYNC) ======

    private void AvatarPortraitBrowse_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "Ảnh|*.jpg;*.jpeg;*.png;*.webp;*.bmp|Tất cả|*.*" };
        if (dialog.ShowDialog() == true) AvatarPortraitBox.Text = dialog.FileName;
    }

    private void LipSyncToolDirBrowse_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog();
        if (dialog.ShowDialog() == true) LipSyncToolDirBox.Text = dialog.FolderName;
    }

    private ScriptDocument SaveGeneratedScript(Product product, GeneratedScript generated)
    {
        var script = new ScriptDocument
        {
            Title = generated.Title,
            Body = generated.FullText,
            ProductId = product.Id,
            Status = ScriptStatus.Draft
        };
        _database.SaveScript(script);
        int order = 0;
        foreach (var segment in generated.Segments)
            _database.SaveScriptSegment(new ScriptSegment { ScriptId = script.Id, Title = segment.Title, Body = segment.Body, SequenceOrder = order++ });
        return script;
    }

    private void GenerateAvatarScript_Click(object sender, RoutedEventArgs e)
    {
        if (AvatarProductBox.SelectedItem is not Product product) { MessageBox.Show("Chọn sản phẩm trước."); return; }
        var generated = ProductScriptService.Generate(product);
        var script = SaveGeneratedScript(product, generated);
        AvatarScriptPreviewBox.Text = generated.FullText;
        RefreshScripts();
        Log($"Đã sinh kịch bản từ sản phẩm '{product.Name}' (kịch bản #{script.Id}).");
        MessageBox.Show("Đã sinh kịch bản và lưu vào tab Kịch bản (trạng thái Nháp). Xem nội dung ở ô bên trên.");
    }

    private void AvatarSourceVideoBrowse_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "Video|*.mp4;*.mov;*.avi;*.mkv;*.webm|Tất cả|*.*" };
        if (dialog.ShowDialog() == true) AvatarSourceVideoBox.Text = dialog.FileName;
    }

    private async void CreateAvatarVideo_Click(object sender, RoutedEventArgs e)
    {
        if (AvatarProductBox.SelectedItem is not Product product) { MessageBox.Show("Chọn sản phẩm trước."); return; }
        // Source priority: explicit model video > product video > portrait
        // image > product image. A video source keeps the model's own
        // motion/expressions and only re-syncs the lips.
        string portrait = AvatarSourceVideoBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(portrait) || !File.Exists(portrait)) portrait = product.VideoPath?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(portrait) || !File.Exists(portrait)) portrait = AvatarPortraitBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(portrait) || !File.Exists(portrait)) portrait = product.ImagePath?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(portrait) || !File.Exists(portrait)) { MessageBox.Show("Chưa có nguồn nhân vật (chọn video người mẫu, ảnh chân dung, hoặc đặt ảnh/video cho sản phẩm)."); return; }
        bool sourceIsVideo = LipSyncService.IsVideoSource(portrait);
        if (!int.TryParse(TtsRateBox.Text, out int rate)) rate = 0;
        if (!int.TryParse(TtsVolumeBox.Text, out int volume)) volume = 100;

        _database.SetSetting("LipSync.ToolDir", LipSyncToolDirBox.Text.Trim());
        _database.SetSetting("LipSync.Python", LipSyncPythonBox.Text.Trim());

        var generated = ProductScriptService.Generate(product);
        AvatarScriptPreviewBox.Text = generated.FullText;
        string voice = TtsVoiceBox.SelectedItem as string ?? "";
        string stamp = DateTime.Now.ToString("yyyyMMddHHmmss");
        string wav = Path.Combine(AppDataFolder("Audio"), $"Avatar_{product.Id}_{stamp}.wav");
        string videoOut = Path.Combine(AppDataFolder("Videos"), $"Avatar_{product.Id}_{stamp}.mp4");
        long jobId = _database.CreateAiJob("AvatarLipSync", product.Name);
        RefreshAiJobs();
        Log("Đang tạo video avatar khớp khẩu hình cho: " + product.Name);
        try
        {
            await Task.Run(() => _tts.SynthesizeToWaveFile(generated.FullText, wav, voice, rate, volume));
            _database.AddMedia(new MediaItem { Title = "Giọng đọc avatar — " + product.Name, FilePath = wav, MediaType = "audio" });

            string output;
            string? ffmpegPath = _compose.ResolveFfmpegPath(FfmpegPathBox.Text.Trim());
            if (_lipSync.IsConfigured(LipSyncToolDirBox.Text.Trim(), LipSyncPythonBox.Text.Trim(), out string python))
            {
                Log(sourceIsVideo
                    ? "Đang chạy SadTalker với VIDEO nguồn nhân vật (giữ cử động gốc, khớp khẩu hình theo giọng đọc — có thể mất vài phút)..."
                    : "Đang chạy SadTalker khớp khẩu hình (có thể mất vài phút)...");
                output = await Task.Run(() => _lipSync.Generate(LipSyncToolDirBox.Text.Trim(), python, portrait, wav, AppDataFolder("Videos"), ffmpegPath));
                Log("SadTalker xong: " + output);
            }
            else
            {
                if (ffmpegPath == null) throw new InvalidOperationException("Chưa cấu hình SadTalker và cũng không tìm thấy ffmpeg. Cài SadTalker (khớp khẩu hình) hoặc ffmpeg (ghép thường) rồi thử lại.");
                Log("Chưa có SadTalker — ghép video thường bằng ffmpeg (không khớp môi).");
                await Task.Run(() => _compose.Compose(ffmpegPath, portrait, wav, videoOut));
                output = videoOut;
            }
            _database.CompleteAiJob(jobId, output);
            _database.AddMedia(new MediaItem { Title = "Avatar — " + product.Name, FilePath = output, MediaType = "video" });
            RefreshMedia();
            MessageBox.Show("Đã tạo video avatar và thêm vào Thư viện media:\n" + output);
        }
        catch (Exception ex)
        {
            _database.FailAiJob(jobId, ex.Message);
            Log("Tạo video avatar lỗi: " + ex.Message);
            MessageBox.Show(ex.Message, "Lỗi tạo video avatar", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        RefreshAiJobs();
    }

    // ====== V2: COMMENT FILTER ======

    private void ImportCommentsFile_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "File text|*.txt|Tất cả|*.*" };
        if (dialog.ShowDialog() == true)
        {
            FilterInputBox.Text = File.ReadAllText(dialog.FileName);
            Log("Đã nhập danh sách bình luận từ file: " + dialog.FileName);
        }
    }

    private void FilterComments_Click(object sender, RoutedEventArgs e)
    {
        var parsed = CommentFilterService.ParseLines(FilterInputBox.Text);
        if (parsed.Count == 0) { MessageBox.Show("Chưa có bình luận nào để lọc (mỗi dòng một bình luận)."); return; }
        _database.SetSetting("CommentBlockWords", BlockWordsBox.Text);
        var blockWords = BlockWordsBox.Text.Split('\n').Select(w => w.Trim()).Where(w => w.Length > 0).ToList();
        _filteredComments = _commentFilter.Filter(parsed, blockWords, _products.ToList(), LivePinnedProductBox.SelectedItem as Product);
        FilterResultsListBox.ItemsSource = _filteredComments;
        FilterDetailBox.Clear();
        int questions = _filteredComments.Count(c => c.Category == CommentCategory.Question);
        int hidden = _filteredComments.Count(c => c.Category is CommentCategory.Spam or CommentCategory.Blocked);
        Log($"Đã lọc {_filteredComments.Count} bình luận: {questions} câu hỏi ưu tiên, {hidden} spam/từ cấm cần ẩn.");
    }

    private void FilterResultsListBox_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (FilterResultsListBox.SelectedItem is not FilteredComment item) { FilterDetailBox.Clear(); return; }
        FilterDetailBox.Text = $"{item.Author}: {item.Content}\nPhân loại: {item.CategoryDisplay}{(string.IsNullOrEmpty(item.Reason) ? "" : " — " + item.Reason)}\n{(string.IsNullOrEmpty(item.ConfidenceDisplay) ? "" : item.ConfidenceDisplay + " — loại câu hỏi: " + item.QuestionType + "\n")}Gợi ý trả lời: {(string.IsNullOrEmpty(item.SuggestedReply) ? "(không — bình luận bị ẩn)" : item.SuggestedReply)}";
    }

    private void SaveFilteredQuestions_Click(object sender, RoutedEventArgs e)
    {
        var questions = _filteredComments.Where(c => c.Category == CommentCategory.Question).ToList();
        if (questions.Count == 0) { MessageBox.Show("Chưa có kết quả lọc hoặc không có câu hỏi nào. Bấm 'Lọc + gợi ý trả lời' trước."); return; }
        foreach (var q in questions)
            _database.SaveChatMessage(new ChatMessage { Author = q.Author, Content = q.Content, SuggestedReply = q.SuggestedReply });
        RefreshChatMessages();
        Log($"Đã lưu {questions.Count} câu hỏi vào danh sách bình luận để trả lời dần.");
        MessageBox.Show($"Đã lưu {questions.Count} câu hỏi vào mục 'Bình luận đã lưu'.");
    }

    // ====== V2: TIKTOK SHOP ======

    private TikTokShopConfig ReadTikTokConfigFromUi() => new()
    {
        AppKey = TikTokAppKeyBox.Text.Trim(),
        AppSecret = TikTokAppSecretBox.Password,
        AccessToken = TikTokAccessTokenBox.Password,
        RefreshToken = TikTokRefreshTokenBox.Password,
        ShopCipher = TikTokShopCipherBox.Text.Trim()
    };

    private void SaveTikTokCredentials_Click(object sender, RoutedEventArgs e)
    {
        TikTokCredentialStore.Save(_database, ReadTikTokConfigFromUi());
        _database.SetSetting("TikTok.CategoryId", TikTokCategoryBox.Text.Trim());
        _database.SetSetting("TikTok.WarehouseId", TikTokWarehouseBox.Text.Trim());
        TikTokStatusText.Text = "Trạng thái: đã lưu thông tin (mã hóa DPAPI).";
        Log("Đã lưu thông tin TikTok Shop (đã mã hóa).");
    }

    private void ClearTikTokCredentials_Click(object sender, RoutedEventArgs e)
    {
        TikTokCredentialStore.Clear(_database);
        TikTokAppKeyBox.Clear(); TikTokAppSecretBox.Clear(); TikTokAccessTokenBox.Clear(); TikTokRefreshTokenBox.Clear(); TikTokShopCipherBox.Clear();
        TikTokStatusText.Text = "Trạng thái: đã xóa thông tin đã lưu.";
        Log("Đã xóa thông tin TikTok Shop đã lưu.");
    }

    private async void TestTikTokConnection_Click(object sender, RoutedEventArgs e)
    {
        var config = ReadTikTokConfigFromUi();
        if (string.IsNullOrWhiteSpace(config.AppKey) || string.IsNullOrWhiteSpace(config.AppSecret) || string.IsNullOrWhiteSpace(config.AccessToken))
        { MessageBox.Show("Cần App Key, App Secret và Access Token để kiểm tra kết nối."); return; }
        TikTokStatusText.Text = "Trạng thái: đang kiểm tra...";
        try
        {
            var shops = await new TikTokShopClient(config).GetAuthorizedShopsAsync();
            if (shops.Count == 0) { TikTokStatusText.Text = "Trạng thái: kết nối OK nhưng chưa có shop nào ủy quyền cho app."; return; }
            var first = shops[0];
            TikTokStatusText.Text = $"Trạng thái: KẾT NỐI OK — {shops.Count} shop. Shop đầu: {first.Name} ({first.Region}).";
            if (string.IsNullOrWhiteSpace(TikTokShopCipherBox.Text)) TikTokShopCipherBox.Text = first.Cipher;
            Log($"TikTok Shop: kết nối OK, {shops.Count} shop ủy quyền.");
        }
        catch (Exception ex)
        {
            TikTokStatusText.Text = "Trạng thái: lỗi — " + ex.Message;
            Log("TikTok Shop kiểm tra lỗi: " + ex.Message);
        }
    }

    private async void RefreshTikTokToken_Click(object sender, RoutedEventArgs e)
    {
        var config = ReadTikTokConfigFromUi();
        if (string.IsNullOrWhiteSpace(config.RefreshToken)) { MessageBox.Show("Chưa có Refresh Token."); return; }
        try
        {
            var (access, refresh) = await new TikTokShopClient(config).RefreshAccessTokenAsync();
            TikTokAccessTokenBox.Password = access;
            TikTokRefreshTokenBox.Password = refresh;
            TikTokCredentialStore.Save(_database, ReadTikTokConfigFromUi());
            TikTokStatusText.Text = "Trạng thái: đã làm mới Access Token và lưu lại (mã hóa).";
            Log("TikTok Shop: đã làm mới Access Token.");
        }
        catch (Exception ex)
        {
            TikTokStatusText.Text = "Trạng thái: làm mới token lỗi — " + ex.Message;
            Log("TikTok Shop làm mới token lỗi: " + ex.Message);
        }
    }

    private static string MapTikTokOrderStatus(string status) => status switch
    {
        "UNPAID" => OrderStatus.New,
        "ON_HOLD" or "AWAITING_SHIPMENT" or "PARTIALLY_SHIPPING" => OrderStatus.Confirmed,
        "AWAITING_COLLECTION" or "IN_TRANSIT" => OrderStatus.Shipped,
        "DELIVERED" or "COMPLETED" => OrderStatus.Done,
        "CANCELLED" => OrderStatus.Cancelled,
        _ => OrderStatus.New
    };

    private async void ImportTikTokOrders_Click(object sender, RoutedEventArgs e)
    {
        var config = ReadTikTokConfigFromUi();
        if (!config.IsComplete) { MessageBox.Show("Thông tin TikTok Shop chưa đủ (App Key, App Secret, Access Token, Shop Cipher). Lưu thông tin trước."); return; }
        TikTokStatusText.Text = "Trạng thái: đang lấy đơn...";
        try
        {
            var orders = await new TikTokShopClient(config).SearchOrdersAsync(20);
            int added = 0, updated = 0;
            foreach (var remote in orders)
            {
                string externalRef = "TT-" + remote.Id;
                var existing = _database.GetOrderByExternalRef(externalRef);
                var order = new Order
                {
                    Id = existing?.Id ?? 0,
                    CustomerName = remote.CustomerName,
                    ProductName = remote.ProductName,
                    Quantity = remote.Quantity,
                    TotalAmount = remote.TotalAmount,
                    Status = MapTikTokOrderStatus(remote.Status),
                    Note = "TikTok Shop — trạng thái gốc: " + remote.Status,
                    ExternalRef = externalRef
                };
                _database.SaveOrder(order);
                if (existing == null) added++; else updated++;
            }
            RefreshOrders();
            TikTokStatusText.Text = $"Trạng thái: đã lấy {orders.Count} đơn ({added} đơn mới, {updated} cập nhật). Xem ở tab Bình luận & Đơn hàng.";
            Log($"TikTok Shop: lấy {orders.Count} đơn ({added} mới, {updated} cập nhật).");
        }
        catch (Exception ex)
        {
            TikTokStatusText.Text = "Trạng thái: lấy đơn lỗi — " + ex.Message;
            Log("TikTok Shop lấy đơn lỗi: " + ex.Message);
        }
    }

    private async void PostTikTokProduct_Click(object sender, RoutedEventArgs e)
    {
        var config = ReadTikTokConfigFromUi();
        if (!config.IsComplete) { MessageBox.Show("Thông tin TikTok Shop chưa đủ. Lưu thông tin trước."); return; }
        if (TikTokProductBox.SelectedItem is not Product product) { MessageBox.Show("Chọn sản phẩm để đăng."); return; }
        if (string.IsNullOrWhiteSpace(TikTokCategoryBox.Text) || string.IsNullOrWhiteSpace(TikTokWarehouseBox.Text))
        { MessageBox.Show("Cần Category ID và Warehouse ID của shop."); return; }
        if (string.IsNullOrWhiteSpace(product.ImagePath) || !File.Exists(product.ImagePath))
        { MessageBox.Show("Sản phẩm chưa có ảnh (ImagePath) — TikTok bắt buộc có ảnh chính."); return; }
        if (!int.TryParse(TikTokStockBox.Text, out int stock) || stock < 0) { MessageBox.Show("Tồn kho phải là số >= 0."); return; }
        TikTokStatusText.Text = "Trạng thái: đang đăng sản phẩm...";
        try
        {
            var client = new TikTokShopClient(config);
            string imageUri = await client.UploadImageAsync(product.ImagePath);
            string description = string.IsNullOrWhiteSpace(product.Description) ? product.Name : product.Description;
            string productId = await client.CreateProductAsync(product.Name, description, TikTokCategoryBox.Text.Trim(),
                new List<string> { imageUri }, product.EffectivePrice, stock, TikTokWarehouseBox.Text.Trim());
            TikTokStatusText.Text = $"Trạng thái: ĐÃ ĐĂNG sản phẩm '{product.Name}' — TikTok product_id: {productId}";
            Log($"TikTok Shop: đã đăng sản phẩm {product.Name} (id {productId}).");
            MessageBox.Show("Đã đăng sản phẩm lên TikTok Shop.\nProduct ID: " + productId);
        }
        catch (Exception ex)
        {
            TikTokStatusText.Text = "Trạng thái: đăng sản phẩm lỗi — " + ex.Message;
            Log("TikTok Shop đăng sản phẩm lỗi: " + ex.Message);
            MessageBox.Show(ex.Message, "Lỗi đăng sản phẩm", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    // ====== V2: LIVE COMMENTS (REAL-TIME FEED + AUTO REPLY) ======

    private string ResolvePythonPath()
    {
        foreach (string candidate in new[] { LivePythonBox.Text.Trim(), LipSyncPythonBox.Text.Trim() })
            if (!string.IsNullOrWhiteSpace(candidate) && File.Exists(candidate)) return candidate;
        string? pathEnv = Environment.GetEnvironmentVariable("PATH");
        if (pathEnv != null)
        {
            foreach (string dir in pathEnv.Split(Path.PathSeparator))
            {
                string exe = Path.Combine(dir.Trim(), "python.exe");
                if (File.Exists(exe)) return exe;
            }
        }
        return "";
    }

    private void StartLiveComments_Click(object sender, RoutedEventArgs e)
    {
        string username = LiveUsernameBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(username)) { MessageBox.Show("Nhập unique_id kênh TikTok đang live (ví dụ @tencuaban)."); return; }
        string? script = LiveCommentService.FindReaderScript();
        if (script == null)
        {
            MessageBox.Show("Không tìm thấy tools/live_comment_reader.py. Khi đóng gói, chép thư mục 'tools' nằm cạnh file .exe của ứng dụng (hoặc chạy app từ thư mục mã nguồn).", "Thiếu script đọc live", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        string python = ResolvePythonPath();
        if (string.IsNullOrWhiteSpace(python)) { MessageBox.Show("Không tìm thấy python.exe. Cài Python, chạy 'pip install TikTokLive', rồi điền đường dẫn python.exe nếu cần."); return; }

        _database.SetSetting("LiveComment.Username", username);
        _database.SetSetting("LiveComment.Python", LivePythonBox.Text.Trim());
        _database.SetSetting("LiveComment.SignApiKey", TikTokCredentialStore.ProtectValue(LiveSignKeyBox.Password));
        try
        {
            _liveComments.Start(python, script, username, LiveSignKeyBox.Password);
            LiveStatusText.Text = "Trạng thái: đang kết nối tới phòng live của " + username + "...";
            Log("Đã bắt đầu đọc bình luận live: " + username);
        }
        catch (Exception ex)
        {
            LiveStatusText.Text = "Trạng thái: lỗi khởi động — " + ex.Message;
            MessageBox.Show(ex.Message, "Lỗi đọc bình luận live", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void StopLiveComments_Click(object sender, RoutedEventArgs e)
    {
        _liveComments.Stop();
        LiveStatusText.Text = "Trạng thái: đã dừng.";
        Log("Đã dừng đọc bình luận live.");
    }

    private void OnLiveCommentReceived(LiveComment comment)
    {
        // The owner's 6-step pipeline: receive -> classify -> product lookup
        // -> generate -> confidence check -> deliver by band.
        var blockWords = BlockWordsBox.Text.Split('\n').Select(w => w.Trim()).Where(w => w.Length > 0).ToList();
        var pinned = LivePinnedProductBox.SelectedItem as Product;
        var result = _replyPipeline.Process(comment.Author, comment.Content, _products.ToList(), pinned, blockWords);

        string line;
        switch (result.Category)
        {
            case CommentCategory.Spam:
            case CommentCategory.Blocked:
                line = $"[{comment.ReceivedAt:HH:mm:ss}] (đã ẩn — {result.Reasons.FirstOrDefault()}) {comment.Author}: {comment.Content}";
                break;
            case CommentCategory.Question when result.Level == ConfidenceLevel.High:
                line = $"[{comment.ReceivedAt:HH:mm:ss}] {comment.Author}: {comment.Content}\n    → TRẢ LỜI (tin cậy {result.Confidence}% — tự phát): {result.Answer}";
                break;
            case CommentCategory.Question when result.Level == ConfidenceLevel.Medium:
                line = $"[{comment.ReceivedAt:HH:mm:ss}] {comment.Author}: {comment.Content}\n    → GỢI Ý (tin cậy {result.Confidence}% — chờ duyệt): {result.Answer}";
                break;
            case CommentCategory.Question:
                line = $"[{comment.ReceivedAt:HH:mm:ss}] {comment.Author}: {comment.Content}\n    → CẦN TRẢ LỜI TAY (tin cậy {result.Confidence}%): {string.Join(" ", result.Reasons)}";
                break;
            default:
                line = $"[{comment.ReceivedAt:HH:mm:ss}] {comment.Author}: {comment.Content}";
                break;
        }
        _liveFeed.Insert(0, line);
        while (_liveFeed.Count > 200) _liveFeed.RemoveAt(_liveFeed.Count - 1);

        if (result.Category == CommentCategory.Question)
        {
            _database.SaveChatMessage(new ChatMessage { Author = comment.Author, Content = comment.Content, SuggestedReply = result.Answer });
            RefreshChatMessages();
            // Step 6 gate: ONLY high-confidence answers are spoken on the live.
            if (result.Level == ConfidenceLevel.High && LiveAutoSpeakBox.IsChecked == true && !string.IsNullOrWhiteSpace(result.Answer))
            {
                string spoken = result.Answer.Length > 280 ? result.Answer[..280] : result.Answer;
                EnqueueSpeech($"Trả lời bạn {comment.Author}: {spoken}");
            }
        }
    }

    private void ClearPin_Click(object sender, RoutedEventArgs e) => LivePinnedProductBox.SelectedItem = null;

    private void DeleteLiveArchive_Click(object sender, RoutedEventArgs e)
    {
        if (LiveArchiveListBox.SelectedItem is not ChatMessage message) { MessageBox.Show("Chọn một mục trong kho bình luận đã lưu."); return; }
        _database.DeleteChatMessage(message.Id);
        RefreshChatMessages();
        Log("Đã xóa một bình luận khỏi kho lưu.");
    }

    private void LiveArchiveMarkReplied_Click(object sender, RoutedEventArgs e)
    {
        if (LiveArchiveListBox.SelectedItem is not ChatMessage message) { MessageBox.Show("Chọn một mục trong kho bình luận đã lưu."); return; }
        message.IsReplied = true;
        _database.SaveChatMessage(message);
        RefreshChatMessages();
        Log("Đã đánh dấu đã trả lời: " + message.Content);
    }

    private async void ShowInsertOnObs_Click(object sender, RoutedEventArgs e)
    {
        if (LiveInsertBox.SelectedItem is not MediaItem item) { MessageBox.Show("Chọn media insert trong thư viện."); return; }
        if (!_obs.IsConnected) { MessageBox.Show("Chưa kết nối OBS. Kết nối OBS ở tab Tổng quan trước.", "Chưa kết nối OBS", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
        try
        {
            string inputName = ObsInputNameBox.Text.Trim();
            await _obs.SetMediaFileAsync(inputName, item.FilePath);
            await _obs.PlayMediaAsync(inputName);
            Log("Đã chiếu insert lên OBS: " + item.Title);
        }
        catch (Exception ex)
        {
            Log("Chiếu insert lỗi: " + ex.Message);
            MessageBox.Show(ex.Message, "Lỗi chiếu insert", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void EnqueueSpeech(string text)
    {
        lock (_speechQueue)
        {
            _speechQueue.Enqueue(text);
            if (_speechLoopRunning) return;
            _speechLoopRunning = true;
        }
        _ = Task.Run(async () =>
        {
            while (true)
            {
                string next;
                lock (_speechQueue)
                {
                    if (_speechQueue.Count == 0) { _speechLoopRunning = false; return; }
                    next = _speechQueue.Dequeue();
                }
                string voice = "";
                int rate = 0, volume = 100;
                Dispatcher.Invoke(() =>
                {
                    voice = TtsVoiceBox.SelectedItem as string ?? "";
                    if (!int.TryParse(TtsRateBox.Text, out rate)) rate = 0;
                    if (!int.TryParse(TtsVolumeBox.Text, out volume)) volume = 100;
                });
                _tts.SpeakLive(next, voice, rate, volume);
                // Rough pacing: Vietnamese TTS speaks ~14 chars/second.
                await Task.Delay(Math.Max(2500, next.Length * 75));
            }
        });
    }

    // ====== V2: SHOPEE OPEN PLATFORM ======

    private ShopeeConfig ReadShopeeConfigFromUi() => new()
    {
        PartnerId = long.TryParse(ShopeePartnerIdBox.Text.Trim(), out var p) ? p : 0,
        PartnerKey = ShopeePartnerKeyBox.Password,
        ShopId = long.TryParse(ShopeeShopIdBox.Text.Trim(), out var s) ? s : 0,
        AccessToken = ShopeeAccessTokenBox.Password,
        RefreshToken = ShopeeRefreshTokenBox.Password
    };

    private void SaveShopeeCredentials_Click(object sender, RoutedEventArgs e)
    {
        ShopeeCredentialStore.Save(_database, ReadShopeeConfigFromUi());
        _database.SetSetting("Shopee.CategoryId", ShopeeCategoryBox.Text.Trim());
        _database.SetSetting("Shopee.LogisticId", ShopeeLogisticBox.Text.Trim());
        ShopeeStatusText.Text = "Trạng thái: đã lưu thông tin (mã hóa DPAPI).";
        Log("Đã lưu thông tin Shopee (đã mã hóa).");
    }

    private void ClearShopeeCredentials_Click(object sender, RoutedEventArgs e)
    {
        ShopeeCredentialStore.Clear(_database);
        ShopeePartnerIdBox.Clear(); ShopeePartnerKeyBox.Clear(); ShopeeShopIdBox.Clear();
        ShopeeAccessTokenBox.Clear(); ShopeeRefreshTokenBox.Clear(); ShopeeAuthCodeBox.Clear();
        ShopeeStatusText.Text = "Trạng thái: đã xóa thông tin đã lưu.";
        Log("Đã xóa thông tin Shopee đã lưu.");
    }

    private async void ExchangeShopeeCode_Click(object sender, RoutedEventArgs e)
    {
        var config = ReadShopeeConfigFromUi();
        if (config.PartnerId <= 0 || string.IsNullOrWhiteSpace(config.PartnerKey) || config.ShopId <= 0)
        { MessageBox.Show("Cần Partner ID, Partner Key và Shop ID để đổi code."); return; }
        if (string.IsNullOrWhiteSpace(ShopeeAuthCodeBox.Text)) { MessageBox.Show("Nhập mã ủy quyền (code) Shopee trả về sau khi shop ủy quyền."); return; }
        ShopeeStatusText.Text = "Trạng thái: đang đổi code lấy token...";
        try
        {
            var (access, refresh) = await new ShopeeClient(config).ExchangeCodeAsync(ShopeeAuthCodeBox.Text.Trim());
            ShopeeAccessTokenBox.Password = access;
            ShopeeRefreshTokenBox.Password = refresh;
            ShopeeCredentialStore.Save(_database, ReadShopeeConfigFromUi());
            ShopeeAuthCodeBox.Clear();
            ShopeeStatusText.Text = "Trạng thái: đã lấy được token và lưu lại (mã hóa). Access Token hạn 4 giờ — hết hạn bấm 'Làm mới Access Token'.";
            Log("Shopee: đã đổi code lấy token thành công.");
        }
        catch (Exception ex)
        {
            ShopeeStatusText.Text = "Trạng thái: đổi code lỗi — " + ex.Message;
            Log("Shopee đổi code lỗi: " + ex.Message);
        }
    }

    private async void TestShopeeConnection_Click(object sender, RoutedEventArgs e)
    {
        var config = ReadShopeeConfigFromUi();
        if (!config.IsComplete) { MessageBox.Show("Thông tin Shopee chưa đủ (Partner ID, Partner Key, Shop ID, Access Token). Đổi code lấy token trước."); return; }
        ShopeeStatusText.Text = "Trạng thái: đang kiểm tra...";
        try
        {
            string info = await new ShopeeClient(config).GetShopInfoAsync();
            ShopeeStatusText.Text = "Trạng thái: KẾT NỐI OK — shop: " + info;
            Log("Shopee: kết nối OK, shop " + info);
        }
        catch (Exception ex)
        {
            ShopeeStatusText.Text = "Trạng thái: lỗi — " + ex.Message;
            Log("Shopee kiểm tra lỗi: " + ex.Message);
        }
    }

    private async void RefreshShopeeToken_Click(object sender, RoutedEventArgs e)
    {
        var config = ReadShopeeConfigFromUi();
        if (string.IsNullOrWhiteSpace(config.RefreshToken)) { MessageBox.Show("Chưa có Refresh Token."); return; }
        try
        {
            var (access, refresh) = await new ShopeeClient(config).RefreshAccessTokenAsync();
            ShopeeAccessTokenBox.Password = access;
            ShopeeRefreshTokenBox.Password = refresh;
            ShopeeCredentialStore.Save(_database, ReadShopeeConfigFromUi());
            ShopeeStatusText.Text = "Trạng thái: đã làm mới Access Token và lưu lại (mã hóa).";
            Log("Shopee: đã làm mới Access Token.");
        }
        catch (Exception ex)
        {
            ShopeeStatusText.Text = "Trạng thái: làm mới token lỗi — " + ex.Message;
            Log("Shopee làm mới token lỗi: " + ex.Message);
        }
    }

    private static string MapShopeeOrderStatus(string status) => status switch
    {
        "UNPAID" => OrderStatus.New,
        "READY_TO_SHIP" or "PROCESSED" or "RETRY_SHIP" => OrderStatus.Confirmed,
        "SHIPPED" => OrderStatus.Shipped,
        "COMPLETED" => OrderStatus.Done,
        "IN_CANCEL" or "CANCELLED" => OrderStatus.Cancelled,
        _ => OrderStatus.New
    };

    private async void ImportShopeeOrders_Click(object sender, RoutedEventArgs e)
    {
        var config = ReadShopeeConfigFromUi();
        if (!config.IsComplete) { MessageBox.Show("Thông tin Shopee chưa đủ. Lưu thông tin trước."); return; }
        ShopeeStatusText.Text = "Trạng thái: đang lấy đơn...";
        try
        {
            var orders = await new ShopeeClient(config).GetRecentOrdersAsync(20);
            int added = 0, updated = 0;
            foreach (var remote in orders)
            {
                string externalRef = "SP-" + remote.OrderSn;
                var existing = _database.GetOrderByExternalRef(externalRef);
                var order = new Order
                {
                    Id = existing?.Id ?? 0,
                    CustomerName = remote.CustomerName,
                    ProductName = remote.ProductName,
                    Quantity = remote.Quantity,
                    TotalAmount = remote.TotalAmount,
                    Status = MapShopeeOrderStatus(remote.Status),
                    Note = "Shopee — trạng thái gốc: " + remote.Status,
                    ExternalRef = externalRef
                };
                _database.SaveOrder(order);
                if (existing == null) added++; else updated++;
            }
            RefreshOrders();
            ShopeeStatusText.Text = $"Trạng thái: đã lấy {orders.Count} đơn 7 ngày gần nhất ({added} đơn mới, {updated} cập nhật). Xem ở tab Bình luận & Đơn hàng.";
            Log($"Shopee: lấy {orders.Count} đơn ({added} mới, {updated} cập nhật).");
        }
        catch (Exception ex)
        {
            ShopeeStatusText.Text = "Trạng thái: lấy đơn lỗi — " + ex.Message;
            Log("Shopee lấy đơn lỗi: " + ex.Message);
        }
    }

    private async void PostShopeeProduct_Click(object sender, RoutedEventArgs e)
    {
        var config = ReadShopeeConfigFromUi();
        if (!config.IsComplete) { MessageBox.Show("Thông tin Shopee chưa đủ. Lưu thông tin trước."); return; }
        if (ShopeeProductBox.SelectedItem is not Product product) { MessageBox.Show("Chọn sản phẩm để đăng."); return; }
        if (!long.TryParse(ShopeeCategoryBox.Text.Trim(), out long categoryId) || categoryId <= 0)
        { MessageBox.Show("Cần Category ID (số) đúng danh mục lá của Shopee."); return; }
        if (!long.TryParse(ShopeeLogisticBox.Text.Trim(), out long logisticId) || logisticId <= 0)
        { MessageBox.Show("Cần Logistic ID (số) của kênh vận chuyển đã bật trong shop."); return; }
        if (string.IsNullOrWhiteSpace(product.ImagePath) || !File.Exists(product.ImagePath))
        { MessageBox.Show("Sản phẩm chưa có ảnh (ImagePath) — Shopee bắt buộc có ảnh."); return; }
        if (!int.TryParse(ShopeeStockBox.Text, out int stock) || stock < 0) { MessageBox.Show("Tồn kho phải là số >= 0."); return; }
        ShopeeStatusText.Text = "Trạng thái: đang đăng sản phẩm...";
        try
        {
            var client = new ShopeeClient(config);
            string imageId = await client.UploadImageAsync(product.ImagePath);
            string description = string.IsNullOrWhiteSpace(product.Description) ? product.Name : product.Description;
            long itemId = await client.AddItemAsync(product.Name, description, categoryId, imageId, product.EffectivePrice, stock, logisticId);
            ShopeeStatusText.Text = $"Trạng thái: ĐÃ ĐĂNG sản phẩm '{product.Name}' — Shopee item_id: {itemId}";
            Log($"Shopee: đã đăng sản phẩm {product.Name} (item_id {itemId}).");
            MessageBox.Show("Đã đăng sản phẩm lên Shopee.\nItem ID: " + itemId);
        }
        catch (Exception ex)
        {
            ShopeeStatusText.Text = "Trạng thái: đăng sản phẩm lỗi — " + ex.Message;
            Log("Shopee đăng sản phẩm lỗi: " + ex.Message);
            MessageBox.Show(ex.Message, "Lỗi đăng sản phẩm Shopee", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    // ====== V2: CHAT + ORDERS ======

    private void RefreshChatMessages()
    {
        _chatMessages.Clear();
        foreach (var message in _database.GetChatMessages()) _chatMessages.Add(message);
    }

    private void SuggestReply_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(ChatContentBox.Text)) { MessageBox.Show("Nhập nội dung bình luận."); return; }
        ChatSuggestionBox.Text = _commentAssistant.SuggestReply(ChatContentBox.Text.Trim(), _database.GetProducts());
    }

    private void SaveChat_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(ChatContentBox.Text)) { MessageBox.Show("Nhập nội dung bình luận."); return; }
        var message = new ChatMessage
        {
            Id = _selectedChatId,
            Author = ChatAuthorBox.Text.Trim(),
            Content = ChatContentBox.Text.Trim(),
            SuggestedReply = ChatSuggestionBox.Text.Trim()
        };
        _database.SaveChatMessage(message);
        _selectedChatId = 0;
        ChatAuthorBox.Clear(); ChatContentBox.Clear(); ChatSuggestionBox.Clear();
        RefreshChatMessages();
        Log("Đã lưu bình luận khán giả.");
    }

    private void MarkReplied_Click(object sender, RoutedEventArgs e)
    {
        if (ChatListBox.SelectedItem is not ChatMessage message) { MessageBox.Show("Chọn bình luận đã lưu."); return; }
        message.IsReplied = true;
        _database.SaveChatMessage(message);
        RefreshChatMessages();
        Log("Đã đánh dấu bình luận đã trả lời.");
    }

    private void ChatListBox_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (ChatListBox.SelectedItem is not ChatMessage message) return;
        _selectedChatId = message.Id;
        ChatAuthorBox.Text = message.Author;
        ChatContentBox.Text = message.Content;
        ChatSuggestionBox.Text = message.SuggestedReply;
    }

    private void RefreshOrders()
    {
        _orders.Clear();
        foreach (var order in _database.GetOrders()) _orders.Add(order);
    }

    private void UpdateOrderTotal()
    {
        if (OrderProductBox.SelectedItem is Product product && int.TryParse(OrderQuantityBox.Text, out int qty) && qty > 0)
            OrderTotalBox.Text = (product.EffectivePrice * qty).ToString("0");
    }

    private void OrderProductBox_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e) => UpdateOrderTotal();
    private void OrderQuantityBox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e) => UpdateOrderTotal();

    private void SaveOrder_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(OrderCustomerBox.Text)) { MessageBox.Show("Nhập tên khách."); return; }
        if (!int.TryParse(OrderQuantityBox.Text, out int qty) || qty <= 0) { MessageBox.Show("Số lượng không hợp lệ."); return; }
        if (!decimal.TryParse(OrderTotalBox.Text, out decimal total) || total < 0) { MessageBox.Show("Tổng tiền không hợp lệ."); return; }
        var product = OrderProductBox.SelectedItem as Product;
        var order = new Order
        {
            Id = _editingOrderId,
            CustomerName = OrderCustomerBox.Text.Trim(),
            ProductId = product?.Id,
            ProductName = product?.Name ?? "",
            Quantity = qty,
            TotalAmount = total,
            Status = OrderStatusBox.SelectedIndex switch
            {
                1 => OrderStatus.Confirmed,
                2 => OrderStatus.Shipped,
                3 => OrderStatus.Done,
                4 => OrderStatus.Cancelled,
                _ => OrderStatus.New
            },
            Note = OrderNoteBox.Text.Trim()
        };
        _database.SaveOrder(order);
        NewOrder_Click(sender, e);
        RefreshOrders();
        Log("Đã lưu đơn hàng của khách: " + order.CustomerName);
    }

    private void NewOrder_Click(object sender, RoutedEventArgs e)
    {
        _editingOrderId = 0;
        OrderCustomerBox.Clear();
        OrderProductBox.SelectedItem = null;
        OrderQuantityBox.Text = "1";
        OrderTotalBox.Text = "0";
        OrderStatusBox.SelectedIndex = 0;
        OrderNoteBox.Clear();
        OrdersGrid.SelectedItem = null;
    }

    private void DeleteOrder_Click(object sender, RoutedEventArgs e)
    {
        if (OrdersGrid.SelectedItem is not Order order) { MessageBox.Show("Chọn đơn cần xóa."); return; }
        if (MessageBox.Show($"Xóa đơn của khách '{order.CustomerName}'?", "Xác nhận", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        _database.DeleteOrder(order.Id);
        NewOrder_Click(sender, e);
        RefreshOrders();
        Log("Đã xóa đơn hàng #" + order.Id);
    }

    private void OrdersGrid_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (OrdersGrid.SelectedItem is not Order order) return;
        _editingOrderId = order.Id;
        OrderCustomerBox.Text = order.CustomerName;
        OrderProductBox.SelectedItem = _products.FirstOrDefault(p => p.Id == order.ProductId);
        OrderQuantityBox.Text = order.Quantity.ToString();
        OrderTotalBox.Text = order.TotalAmount.ToString("0");
        OrderStatusBox.SelectedIndex = order.Status switch
        {
            OrderStatus.Confirmed => 1,
            OrderStatus.Shipped => 2,
            OrderStatus.Done => 3,
            OrderStatus.Cancelled => 4,
            _ => 0
        };
        OrderNoteBox.Text = order.Note;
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
                // V2 connection recovery: retry with the settings-tab values.
                // The password is only read from the on-screen PasswordBox
                // (never persisted) — if it is empty the retry still runs for
                // password-less OBS setups.
                if (AutoReconnectBox.IsChecked == true && !string.IsNullOrWhiteSpace(SettingsObsUrlBox.Text))
                {
                    try
                    {
                        await _obs.ConnectAsync(SettingsObsUrlBox.Text.Trim(), ObsPasswordBox.Password);
                        _streamStatusWasConnected = true;
                        SetStatus("Đã kết nối OBS (tự kết nối lại)", true);
                        Log("Đã tự kết nối lại OBS thành công.");
                    }
                    catch (Exception) { /* Next 5-second tick retries again. */ }
                }
                return;
            }
            _streamStatusWasConnected = true;
            try
            {
                var stats = await _obs.GetStreamStatsAsync();
                StreamStatusText.Text = stats.Active
                    ? $"Trạng thái stream: ĐANG PHÁT (theo OBS) — {TimeSpan.FromMilliseconds(stats.DurationMs):hh\\:mm\\:ss}, khung hình bị bỏ {stats.SkippedFrames}/{stats.TotalFrames} ({stats.SkippedPercent:0.0}%), nghẽn {stats.Congestion * 100:0}%"
                    : "Trạng thái stream: chưa phát";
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
        _database.SetSetting("FfmpegPath", FfmpegPathBox.Text.Trim());
        _database.SetSetting("AutoReconnect", AutoReconnectBox.IsChecked == true ? "1" : "0");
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
