using AutoLiveStudioV1.Models;
using Microsoft.Data.Sqlite;
using System.IO;

namespace AutoLiveStudioV1.Data;

public sealed class AppDatabase
{
    private readonly string _connectionString;
    private readonly string _dbPath;

    public AppDatabase()
    {
        string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AutoLiveStudio");
        Directory.CreateDirectory(folder);
        _dbPath = Path.Combine(folder, "autolive.db");
        _connectionString = new SqliteConnectionStringBuilder { DataSource = _dbPath }.ToString();
        Initialize();
    }

    /// <summary>Full path of the SQLite file (used by backup/restore, G3).</summary>
    public string DbPath => _dbPath;

    private void Initialize()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = @"
CREATE TABLE IF NOT EXISTS Products(
 Id INTEGER PRIMARY KEY AUTOINCREMENT,
 Name TEXT NOT NULL,
 Price REAL NOT NULL DEFAULT 0,
 Description TEXT NOT NULL DEFAULT '',
 FrequentlyAskedQuestions TEXT NOT NULL DEFAULT ''
);
CREATE TABLE IF NOT EXISTS MediaItems(
 Id INTEGER PRIMARY KEY AUTOINCREMENT,
 Title TEXT NOT NULL,
 FilePath TEXT NOT NULL,
 MediaType TEXT NOT NULL DEFAULT 'video'
);
CREATE TABLE IF NOT EXISTS Scripts(
 Id INTEGER PRIMARY KEY AUTOINCREMENT,
 Title TEXT NOT NULL,
 Body TEXT NOT NULL,
 CreatedAt TEXT NOT NULL
);
CREATE TABLE IF NOT EXISTS ScriptSegments(
 Id INTEGER PRIMARY KEY AUTOINCREMENT,
 ScriptId INTEGER NOT NULL,
 Title TEXT NOT NULL DEFAULT '',
 Body TEXT NOT NULL DEFAULT '',
 SequenceOrder INTEGER NOT NULL DEFAULT 0,
 DurationSeconds INTEGER NOT NULL DEFAULT 0,
 FOREIGN KEY(ScriptId) REFERENCES Scripts(Id) ON DELETE CASCADE
);
CREATE TABLE IF NOT EXISTS Playlists(
 Id INTEGER PRIMARY KEY AUTOINCREMENT,
 Name TEXT NOT NULL,
 Description TEXT,
 RepeatMode INTEGER NOT NULL DEFAULT 0,
 CurrentItemIndex INTEGER NOT NULL DEFAULT 0,
 IsActive INTEGER NOT NULL DEFAULT 0,
 CreatedAt TEXT NOT NULL,
 UpdatedAt TEXT NOT NULL
);
CREATE TABLE IF NOT EXISTS PlaylistItems(
 Id INTEGER PRIMARY KEY AUTOINCREMENT,
 PlaylistId INTEGER NOT NULL,
 MediaFileId INTEGER NOT NULL,
 SequenceOrder INTEGER NOT NULL,
 CreatedAt TEXT NOT NULL,
 FOREIGN KEY(PlaylistId) REFERENCES Playlists(Id) ON DELETE CASCADE,
 FOREIGN KEY(MediaFileId) REFERENCES MediaItems(Id) ON DELETE CASCADE
);
CREATE TABLE IF NOT EXISTS LiveSessions(
 Id INTEGER PRIMARY KEY AUTOINCREMENT,
 StartedAt TEXT NOT NULL,
 EndedAt TEXT,
 ObsInputName TEXT NOT NULL DEFAULT '',
 MediaPath TEXT NOT NULL DEFAULT '',
 Note TEXT NOT NULL DEFAULT ''
);
CREATE TABLE IF NOT EXISTS AppSettings(
 Key TEXT PRIMARY KEY,
 Value TEXT NOT NULL DEFAULT ''
);
CREATE TABLE IF NOT EXISTS SystemLogs(
 Id INTEGER PRIMARY KEY AUTOINCREMENT,
 CreatedAt TEXT NOT NULL,
 Level TEXT NOT NULL DEFAULT 'Info',
 Message TEXT NOT NULL DEFAULT ''
);
CREATE TABLE IF NOT EXISTS Orders(
 Id INTEGER PRIMARY KEY AUTOINCREMENT,
 CustomerName TEXT NOT NULL DEFAULT '',
 ProductId INTEGER,
 ProductName TEXT NOT NULL DEFAULT '',
 Quantity INTEGER NOT NULL DEFAULT 1,
 TotalAmount REAL NOT NULL DEFAULT 0,
 Status TEXT NOT NULL DEFAULT 'New',
 Note TEXT NOT NULL DEFAULT '',
 CreatedAt TEXT NOT NULL
);
CREATE TABLE IF NOT EXISTS ChatMessages(
 Id INTEGER PRIMARY KEY AUTOINCREMENT,
 Author TEXT NOT NULL DEFAULT '',
 Content TEXT NOT NULL DEFAULT '',
 SuggestedReply TEXT NOT NULL DEFAULT '',
 IsReplied INTEGER NOT NULL DEFAULT 0,
 CreatedAt TEXT NOT NULL
);
CREATE TABLE IF NOT EXISTS ChatResponses(
 Id INTEGER PRIMARY KEY AUTOINCREMENT,
 ChatMessageId INTEGER NOT NULL,
 ResponseText TEXT NOT NULL DEFAULT '',
 CreatedAt TEXT NOT NULL,
 FOREIGN KEY(ChatMessageId) REFERENCES ChatMessages(Id) ON DELETE CASCADE
);
CREATE TABLE IF NOT EXISTS AIJobs(
 Id INTEGER PRIMARY KEY AUTOINCREMENT,
 JobType TEXT NOT NULL DEFAULT '',
 Title TEXT NOT NULL DEFAULT '',
 OutputPath TEXT NOT NULL DEFAULT '',
 Status TEXT NOT NULL DEFAULT 'Pending',
 Error TEXT NOT NULL DEFAULT '',
 CreatedAt TEXT NOT NULL,
 FinishedAt TEXT
);
";
        command.ExecuteNonQuery();

        // Migrations for databases created by earlier versions: add the
        // G4/G5 columns in place so existing data is never lost.
        EnsureColumn(connection, "Products", "Sku", "TEXT NOT NULL DEFAULT ''");
        EnsureColumn(connection, "Products", "SalePrice", "REAL NOT NULL DEFAULT 0");
        EnsureColumn(connection, "Products", "Highlights", "TEXT NOT NULL DEFAULT ''");
        EnsureColumn(connection, "Products", "Variants", "TEXT NOT NULL DEFAULT ''");
        EnsureColumn(connection, "Products", "ImagePath", "TEXT NOT NULL DEFAULT ''");
        EnsureColumn(connection, "Products", "VideoPath", "TEXT NOT NULL DEFAULT ''");
        EnsureColumn(connection, "Products", "ProductUrl", "TEXT NOT NULL DEFAULT ''");
        EnsureColumn(connection, "Products", "Status", "TEXT NOT NULL DEFAULT 'Active'");
        EnsureColumn(connection, "MediaItems", "DurationSeconds", "REAL");
        EnsureColumn(connection, "MediaItems", "FileSizeBytes", "INTEGER NOT NULL DEFAULT 0");
        EnsureColumn(connection, "MediaItems", "CreatedAt", "TEXT NOT NULL DEFAULT ''");
        EnsureColumn(connection, "Orders", "ExternalRef", "TEXT NOT NULL DEFAULT ''");
        EnsureColumn(connection, "Scripts", "ProductId", "INTEGER");
        EnsureColumn(connection, "Scripts", "Status", "TEXT NOT NULL DEFAULT 'Draft'");
        EnsureColumn(connection, "Scripts", "UpdatedAt", "TEXT NOT NULL DEFAULT ''");
    }

    private static void EnsureColumn(SqliteConnection connection, string table, string column, string definition)
    {
        using var check = connection.CreateCommand();
        check.CommandText = $"PRAGMA table_info({table})";
        using var reader = check.ExecuteReader();
        while (reader.Read())
        {
            if (string.Equals(reader.GetString(1), column, StringComparison.OrdinalIgnoreCase))
                return;
        }
        reader.Close();
        using var alter = connection.CreateCommand();
        alter.CommandText = $"ALTER TABLE {table} ADD COLUMN {column} {definition}";
        alter.ExecuteNonQuery();
    }

    private static string Now() => DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

    private static long LastInsertRowId(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT last_insert_rowid()";
        return Convert.ToInt64(command.ExecuteScalar());
    }

    // ================= PRODUCTS (G4) =================

    public List<Product> GetProducts(string? statusFilter = null)
    {
        var result = new List<Product>();
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Id, Sku, Name, Price, SalePrice, Description, Highlights, Variants, FrequentlyAskedQuestions, ImagePath, VideoPath, ProductUrl, Status FROM Products"
            + (string.IsNullOrEmpty(statusFilter) ? "" : " WHERE Status=$status")
            + " ORDER BY Id DESC";
        if (!string.IsNullOrEmpty(statusFilter)) command.Parameters.AddWithValue("$status", statusFilter);
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            result.Add(new Product
            {
                Id = reader.GetInt64(0),
                Sku = reader.GetString(1),
                Name = reader.GetString(2),
                Price = Convert.ToDecimal(reader.GetDouble(3)),
                SalePrice = Convert.ToDecimal(reader.GetDouble(4)),
                Description = reader.GetString(5),
                Highlights = reader.GetString(6),
                Variants = reader.GetString(7),
                FrequentlyAskedQuestions = reader.GetString(8),
                ImagePath = reader.GetString(9),
                VideoPath = reader.GetString(10),
                ProductUrl = reader.GetString(11),
                Status = reader.GetString(12)
            });
        }
        return result;
    }

    public void SaveProduct(Product product)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();

        // G4 test rule: a non-empty product code must be unique.
        if (!string.IsNullOrWhiteSpace(product.Sku))
        {
            using var dup = connection.CreateCommand();
            dup.CommandText = "SELECT COUNT(*) FROM Products WHERE Sku=$sku AND Id<>$id";
            dup.Parameters.AddWithValue("$sku", product.Sku.Trim());
            dup.Parameters.AddWithValue("$id", product.Id);
            if (Convert.ToInt64(dup.ExecuteScalar()) > 0)
                throw new InvalidOperationException($"Mã sản phẩm '{product.Sku.Trim()}' đã tồn tại. Hãy dùng mã khác.");
        }

        using var command = connection.CreateCommand();
        if (product.Id == 0)
        {
            command.CommandText = "INSERT INTO Products(Sku,Name,Price,SalePrice,Description,Highlights,Variants,FrequentlyAskedQuestions,ImagePath,VideoPath,ProductUrl,Status) VALUES($sku,$name,$price,$salePrice,$description,$highlights,$variants,$faq,$image,$video,$url,$status)";
        }
        else
        {
            command.CommandText = "UPDATE Products SET Sku=$sku,Name=$name,Price=$price,SalePrice=$salePrice,Description=$description,Highlights=$highlights,Variants=$variants,FrequentlyAskedQuestions=$faq,ImagePath=$image,VideoPath=$video,ProductUrl=$url,Status=$status WHERE Id=$id";
            command.Parameters.AddWithValue("$id", product.Id);
        }
        command.Parameters.AddWithValue("$sku", product.Sku.Trim());
        command.Parameters.AddWithValue("$name", product.Name);
        command.Parameters.AddWithValue("$price", product.Price);
        command.Parameters.AddWithValue("$salePrice", product.SalePrice);
        command.Parameters.AddWithValue("$description", product.Description);
        command.Parameters.AddWithValue("$highlights", product.Highlights);
        command.Parameters.AddWithValue("$variants", product.Variants);
        command.Parameters.AddWithValue("$faq", product.FrequentlyAskedQuestions);
        command.Parameters.AddWithValue("$image", product.ImagePath);
        command.Parameters.AddWithValue("$video", product.VideoPath);
        command.Parameters.AddWithValue("$url", product.ProductUrl);
        command.Parameters.AddWithValue("$status", string.IsNullOrEmpty(product.Status) ? ProductStatus.Active : product.Status);
        command.ExecuteNonQuery();
    }

    public void DeleteProduct(long id)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        // Scripts keep working after their product is deleted: unlink instead
        // of blocking the delete (G3 data rule).
        using (var unlink = connection.CreateCommand())
        {
            unlink.CommandText = "UPDATE Scripts SET ProductId=NULL WHERE ProductId=$id";
            unlink.Parameters.AddWithValue("$id", id);
            unlink.ExecuteNonQuery();
        }
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM Products WHERE Id=$id";
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }

    // ================= MEDIA (G5) =================

    public List<MediaItem> GetMediaItems()
    {
        var result = new List<MediaItem>();
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Id,Title,FilePath,MediaType,DurationSeconds,FileSizeBytes,CreatedAt FROM MediaItems ORDER BY Id DESC";
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            result.Add(new MediaItem
            {
                Id = reader.GetInt64(0),
                Title = reader.GetString(1),
                FilePath = reader.GetString(2),
                MediaType = reader.GetString(3),
                DurationSeconds = reader.IsDBNull(4) ? null : reader.GetDouble(4),
                FileSizeBytes = reader.GetInt64(5),
                CreatedAt = DateTime.TryParse(reader.GetString(6), out var created) ? created : DateTime.MinValue
            });
        }
        return result;
    }

    public void AddMedia(MediaItem item)
    {
        if (item.FileSizeBytes <= 0 && File.Exists(item.FilePath))
            item.FileSizeBytes = new FileInfo(item.FilePath).Length;
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO MediaItems(Title,FilePath,MediaType,DurationSeconds,FileSizeBytes,CreatedAt) VALUES($title,$path,$type,$duration,$size,$created)";
        command.Parameters.AddWithValue("$title", item.Title);
        command.Parameters.AddWithValue("$path", item.FilePath);
        command.Parameters.AddWithValue("$type", item.MediaType);
        command.Parameters.AddWithValue("$duration", (object?)item.DurationSeconds ?? DBNull.Value);
        command.Parameters.AddWithValue("$size", item.FileSizeBytes);
        command.Parameters.AddWithValue("$created", Now());
        command.ExecuteNonQuery();
    }

    /// <summary>Store a duration measured during preview (G5-14/G5-15).</summary>
    public void UpdateMediaDuration(long id, double durationSeconds)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE MediaItems SET DurationSeconds=$duration WHERE Id=$id";
        command.Parameters.AddWithValue("$duration", durationSeconds);
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }

    public void DeleteMedia(long id)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using (var cleanup = connection.CreateCommand())
        {
            cleanup.CommandText = "DELETE FROM PlaylistItems WHERE MediaFileId=$id";
            cleanup.Parameters.AddWithValue("$id", id);
            cleanup.ExecuteNonQuery();
        }
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM MediaItems WHERE Id=$id";
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }

    // ================= SCRIPTS + SEGMENTS (G5) =================

    /// <summary>Quick save used by the Overview tab. Returns the script id.</summary>
    public long SaveScript(string title, string body)
    {
        return SaveScript(new ScriptDocument { Title = title, Body = body, Status = ScriptStatus.Draft });
    }

    public long SaveScript(ScriptDocument script)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        if (script.Id == 0)
        {
            command.CommandText = "INSERT INTO Scripts(Title,Body,CreatedAt,ProductId,Status,UpdatedAt) VALUES($title,$body,$created,$product,$status,$updated)";
            command.Parameters.AddWithValue("$created", Now());
        }
        else
        {
            command.CommandText = "UPDATE Scripts SET Title=$title,Body=$body,ProductId=$product,Status=$status,UpdatedAt=$updated WHERE Id=$id";
            command.Parameters.AddWithValue("$id", script.Id);
        }
        command.Parameters.AddWithValue("$title", script.Title);
        command.Parameters.AddWithValue("$body", script.Body);
        command.Parameters.AddWithValue("$product", (object?)script.ProductId ?? DBNull.Value);
        command.Parameters.AddWithValue("$status", string.IsNullOrEmpty(script.Status) ? ScriptStatus.Draft : script.Status);
        command.Parameters.AddWithValue("$updated", Now());
        command.ExecuteNonQuery();
        if (script.Id == 0) script.Id = LastInsertRowId(connection);
        return script.Id;
    }

    public List<ScriptDocument> GetScripts()
    {
        var result = new List<ScriptDocument>();
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Id,Title,Body,CreatedAt,ProductId,Status,UpdatedAt FROM Scripts ORDER BY Id DESC";
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            result.Add(new ScriptDocument
            {
                Id = reader.GetInt64(0),
                Title = reader.GetString(1),
                Body = reader.GetString(2),
                CreatedAt = DateTime.TryParse(reader.GetString(3), out var c) ? c : DateTime.MinValue,
                ProductId = reader.IsDBNull(4) ? null : reader.GetInt64(4),
                Status = reader.GetString(5),
                UpdatedAt = DateTime.TryParse(reader.GetString(6), out var u) ? u : DateTime.MinValue
            });
        }
        return result;
    }

    public void DeleteScript(long id)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using (var cleanup = connection.CreateCommand())
        {
            cleanup.CommandText = "DELETE FROM ScriptSegments WHERE ScriptId=$id";
            cleanup.Parameters.AddWithValue("$id", id);
            cleanup.ExecuteNonQuery();
        }
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM Scripts WHERE Id=$id";
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }

    public List<ScriptSegment> GetScriptSegments(long scriptId)
    {
        var result = new List<ScriptSegment>();
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Id,ScriptId,Title,Body,SequenceOrder,DurationSeconds FROM ScriptSegments WHERE ScriptId=$scriptId ORDER BY SequenceOrder";
        command.Parameters.AddWithValue("$scriptId", scriptId);
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            result.Add(new ScriptSegment
            {
                Id = reader.GetInt64(0),
                ScriptId = reader.GetInt64(1),
                Title = reader.GetString(2),
                Body = reader.GetString(3),
                SequenceOrder = reader.GetInt32(4),
                DurationSeconds = reader.GetInt32(5)
            });
        }
        return result;
    }

    public long SaveScriptSegment(ScriptSegment segment)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        if (segment.Id == 0)
        {
            command.CommandText = "INSERT INTO ScriptSegments(ScriptId,Title,Body,SequenceOrder,DurationSeconds) VALUES($script,$title,$body,$order,$duration)";
        }
        else
        {
            command.CommandText = "UPDATE ScriptSegments SET Title=$title,Body=$body,SequenceOrder=$order,DurationSeconds=$duration WHERE Id=$id";
            command.Parameters.AddWithValue("$id", segment.Id);
        }
        command.Parameters.AddWithValue("$script", segment.ScriptId);
        command.Parameters.AddWithValue("$title", segment.Title);
        command.Parameters.AddWithValue("$body", segment.Body);
        command.Parameters.AddWithValue("$order", segment.SequenceOrder);
        command.Parameters.AddWithValue("$duration", segment.DurationSeconds);
        command.ExecuteNonQuery();
        if (segment.Id == 0) segment.Id = LastInsertRowId(connection);
        return segment.Id;
    }

    public void DeleteScriptSegment(long id)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM ScriptSegments WHERE Id=$id";
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }

    public void ReorderScriptSegments(List<ScriptSegment> segments)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        foreach (var segment in segments)
        {
            using var command = connection.CreateCommand();
            command.CommandText = "UPDATE ScriptSegments SET SequenceOrder=$order WHERE Id=$id";
            command.Parameters.AddWithValue("$order", segment.SequenceOrder);
            command.Parameters.AddWithValue("$id", segment.Id);
            command.ExecuteNonQuery();
        }
    }

    // ================= PLAYLISTS (G9, unchanged behaviour) =================

    public List<Playlist> GetPlaylists()
    {
        var result = new List<Playlist>();
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Id, Name, Description, RepeatMode, CurrentItemIndex, IsActive, CreatedAt, UpdatedAt FROM Playlists ORDER BY Id DESC";
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            result.Add(new Playlist
            {
                Id = reader.GetInt64(0),
                Name = reader.GetString(1),
                Description = reader.IsDBNull(2) ? "" : reader.GetString(2),
                RepeatMode = (PlaylistRepeatMode)reader.GetInt32(3),
                CurrentItemIndex = reader.GetInt32(4),
                IsActive = reader.GetInt32(5) != 0,
                CreatedAt = DateTime.Parse(reader.GetString(6)),
                UpdatedAt = DateTime.Parse(reader.GetString(7))
            });
        }
        return result;
    }

    public void SavePlaylist(Playlist playlist)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        if (playlist.Id == 0)
        {
            command.CommandText = @"INSERT INTO Playlists(Name,Description,RepeatMode,CurrentItemIndex,IsActive,CreatedAt,UpdatedAt) 
                                    VALUES($name,$description,$mode,$index,$active,$created,$updated)";
            command.Parameters.AddWithValue("$created", Now());
        }
        else
        {
            command.CommandText = @"UPDATE Playlists SET Name=$name,Description=$description,RepeatMode=$mode,CurrentItemIndex=$index,IsActive=$active,UpdatedAt=$updated 
                                    WHERE Id=$id";
            command.Parameters.AddWithValue("$id", playlist.Id);
        }
        command.Parameters.AddWithValue("$name", playlist.Name);
        command.Parameters.AddWithValue("$description", playlist.Description ?? "");
        command.Parameters.AddWithValue("$mode", (int)playlist.RepeatMode);
        command.Parameters.AddWithValue("$index", playlist.CurrentItemIndex);
        command.Parameters.AddWithValue("$active", playlist.IsActive ? 1 : 0);
        command.Parameters.AddWithValue("$updated", Now());
        command.ExecuteNonQuery();
    }

    public void DeletePlaylist(long id)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        // Delete child rows first: SQLite foreign-key cascade is not
        // enforced unless the connection enables it, so do it explicitly.
        using (var cleanup = connection.CreateCommand())
        {
            cleanup.CommandText = "DELETE FROM PlaylistItems WHERE PlaylistId=$id";
            cleanup.Parameters.AddWithValue("$id", id);
            cleanup.ExecuteNonQuery();
        }
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM Playlists WHERE Id=$id";
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }

    public List<PlaylistItem> GetPlaylistItems(long playlistId)
    {
        var result = new List<PlaylistItem>();
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Id, PlaylistId, MediaFileId, SequenceOrder, CreatedAt FROM PlaylistItems WHERE PlaylistId=$playlistId ORDER BY SequenceOrder";
        command.Parameters.AddWithValue("$playlistId", playlistId);
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            result.Add(new PlaylistItem
            {
                Id = reader.GetInt64(0),
                PlaylistId = reader.GetInt64(1),
                MediaFileId = reader.GetInt64(2),
                SequenceOrder = reader.GetInt32(3),
                CreatedAt = DateTime.Parse(reader.GetString(4))
            });
        }
        return result;
    }

    public void AddPlaylistItem(PlaylistItem item)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO PlaylistItems(PlaylistId,MediaFileId,SequenceOrder,CreatedAt) VALUES($playlistId,$mediaId,$order,$created)";
        command.Parameters.AddWithValue("$playlistId", item.PlaylistId);
        command.Parameters.AddWithValue("$mediaId", item.MediaFileId);
        command.Parameters.AddWithValue("$order", item.SequenceOrder);
        command.Parameters.AddWithValue("$created", Now());
        command.ExecuteNonQuery();
    }

    public void DeletePlaylistItem(long id)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM PlaylistItems WHERE Id=$id";
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }

    public void ReorderPlaylistItems(long playlistId, List<PlaylistItem> items)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        foreach (var item in items)
        {
            using var command = connection.CreateCommand();
            command.CommandText = "UPDATE PlaylistItems SET SequenceOrder=$order WHERE Id=$id";
            command.Parameters.AddWithValue("$order", item.SequenceOrder);
            command.Parameters.AddWithValue("$id", item.Id);
            command.ExecuteNonQuery();
        }
    }

    // ================= SETTINGS (G3-08) =================

    public string? GetSetting(string key)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Value FROM AppSettings WHERE Key=$key";
        command.Parameters.AddWithValue("$key", key);
        return command.ExecuteScalar() as string;
    }

    public void SetSetting(string key, string value)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO AppSettings(Key,Value) VALUES($key,$value) ON CONFLICT(Key) DO UPDATE SET Value=$value";
        command.Parameters.AddWithValue("$key", key);
        command.Parameters.AddWithValue("$value", value);
        command.ExecuteNonQuery();
    }

    // ================= SYSTEM LOGS (G3-09) =================

    public void AddSystemLog(string message, string level = "Info")
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO SystemLogs(CreatedAt,Level,Message) VALUES($created,$level,$message)";
        command.Parameters.AddWithValue("$created", Now());
        command.Parameters.AddWithValue("$level", level);
        command.Parameters.AddWithValue("$message", message);
        command.ExecuteNonQuery();
    }

    public List<SystemLogEntry> GetSystemLogs(int limit = 200)
    {
        var result = new List<SystemLogEntry>();
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Id,CreatedAt,Level,Message FROM SystemLogs ORDER BY Id DESC LIMIT $limit";
        command.Parameters.AddWithValue("$limit", limit);
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            result.Add(new SystemLogEntry
            {
                Id = reader.GetInt64(0),
                CreatedAt = DateTime.TryParse(reader.GetString(1), out var c) ? c : DateTime.MinValue,
                Level = reader.GetString(2),
                Message = reader.GetString(3)
            });
        }
        return result;
    }

    // ================= LIVE SESSIONS (G3-07) =================

    public long StartLiveSession(string obsInputName, string mediaPath, string note = "")
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO LiveSessions(StartedAt,ObsInputName,MediaPath,Note) VALUES($started,$input,$media,$note)";
        command.Parameters.AddWithValue("$started", Now());
        command.Parameters.AddWithValue("$input", obsInputName);
        command.Parameters.AddWithValue("$media", mediaPath);
        command.Parameters.AddWithValue("$note", note);
        command.ExecuteNonQuery();
        return LastInsertRowId(connection);
    }

    public void EndLiveSession(long sessionId)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE LiveSessions SET EndedAt=$ended WHERE Id=$id";
        command.Parameters.AddWithValue("$ended", Now());
        command.Parameters.AddWithValue("$id", sessionId);
        command.ExecuteNonQuery();
    }

    public List<LiveSession> GetLiveSessions(int limit = 50)
    {
        var result = new List<LiveSession>();
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Id,StartedAt,EndedAt,ObsInputName,MediaPath,Note FROM LiveSessions ORDER BY Id DESC LIMIT $limit";
        command.Parameters.AddWithValue("$limit", limit);
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            result.Add(new LiveSession
            {
                Id = reader.GetInt64(0),
                StartedAt = DateTime.TryParse(reader.GetString(1), out var s) ? s : DateTime.MinValue,
                EndedAt = reader.IsDBNull(2) ? null : (DateTime.TryParse(reader.GetString(2), out var e) ? e : null),
                ObsInputName = reader.GetString(3),
                MediaPath = reader.GetString(4),
                Note = reader.GetString(5)
            });
        }
        return result;
    }

    // ================= V2: ORDERS =================

    public List<Order> GetOrders()
    {
        var result = new List<Order>();
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Id,CustomerName,ProductId,ProductName,Quantity,TotalAmount,Status,Note,CreatedAt,ExternalRef FROM Orders ORDER BY Id DESC";
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            result.Add(new Order
            {
                Id = reader.GetInt64(0),
                CustomerName = reader.GetString(1),
                ProductId = reader.IsDBNull(2) ? null : reader.GetInt64(2),
                ProductName = reader.GetString(3),
                Quantity = reader.GetInt32(4),
                TotalAmount = Convert.ToDecimal(reader.GetDouble(5)),
                Status = reader.GetString(6),
                Note = reader.GetString(7),
                CreatedAt = DateTime.TryParse(reader.GetString(8), out var c) ? c : DateTime.MinValue,
                ExternalRef = reader.IsDBNull(9) ? "" : reader.GetString(9)
            });
        }
        return result;
    }

    /// <summary>Find an imported order by its external reference (dedupe for TikTok Shop imports).</summary>
    public Order? GetOrderByExternalRef(string externalRef)
    {
        if (string.IsNullOrWhiteSpace(externalRef)) return null;
        return GetOrders().FirstOrDefault(o => string.Equals(o.ExternalRef, externalRef, StringComparison.OrdinalIgnoreCase));
    }

    public long SaveOrder(Order order)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        if (order.Id == 0)
        {
            command.CommandText = "INSERT INTO Orders(CustomerName,ProductId,ProductName,Quantity,TotalAmount,Status,Note,CreatedAt,ExternalRef) VALUES($customer,$productId,$productName,$qty,$total,$status,$note,$created,$ref)";
            command.Parameters.AddWithValue("$created", Now());
        }
        else
        {
            command.CommandText = "UPDATE Orders SET CustomerName=$customer,ProductId=$productId,ProductName=$productName,Quantity=$qty,TotalAmount=$total,Status=$status,Note=$note,ExternalRef=$ref WHERE Id=$id";
            command.Parameters.AddWithValue("$id", order.Id);
        }
        command.Parameters.AddWithValue("$ref", order.ExternalRef ?? "");
        command.Parameters.AddWithValue("$customer", order.CustomerName);
        command.Parameters.AddWithValue("$productId", (object?)order.ProductId ?? DBNull.Value);
        command.Parameters.AddWithValue("$productName", order.ProductName);
        command.Parameters.AddWithValue("$qty", order.Quantity);
        command.Parameters.AddWithValue("$total", order.TotalAmount);
        command.Parameters.AddWithValue("$status", string.IsNullOrEmpty(order.Status) ? OrderStatus.New : order.Status);
        command.Parameters.AddWithValue("$note", order.Note);
        command.ExecuteNonQuery();
        if (order.Id == 0) order.Id = LastInsertRowId(connection);
        return order.Id;
    }

    public void DeleteOrder(long id)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM Orders WHERE Id=$id";
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }

    // ================= V2: CHAT MESSAGES + RESPONSES =================

    public long SaveChatMessage(ChatMessage message)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        if (message.Id == 0)
        {
            command.CommandText = "INSERT INTO ChatMessages(Author,Content,SuggestedReply,IsReplied,CreatedAt) VALUES($author,$content,$suggested,$replied,$created)";
            command.Parameters.AddWithValue("$created", Now());
        }
        else
        {
            command.CommandText = "UPDATE ChatMessages SET Author=$author,Content=$content,SuggestedReply=$suggested,IsReplied=$replied WHERE Id=$id";
            command.Parameters.AddWithValue("$id", message.Id);
        }
        command.Parameters.AddWithValue("$author", message.Author);
        command.Parameters.AddWithValue("$content", message.Content);
        command.Parameters.AddWithValue("$suggested", message.SuggestedReply);
        command.Parameters.AddWithValue("$replied", message.IsReplied ? 1 : 0);
        command.ExecuteNonQuery();
        if (message.Id == 0) message.Id = LastInsertRowId(connection);

        if (!string.IsNullOrWhiteSpace(message.SuggestedReply))
        {
            using var response = connection.CreateCommand();
            response.CommandText = "INSERT INTO ChatResponses(ChatMessageId,ResponseText,CreatedAt) VALUES($chat,$text,$created)";
            response.Parameters.AddWithValue("$chat", message.Id);
            response.Parameters.AddWithValue("$text", message.SuggestedReply);
            response.Parameters.AddWithValue("$created", Now());
            response.ExecuteNonQuery();
        }
        return message.Id;
    }

    public List<ChatMessage> GetChatMessages(int limit = 100)
    {
        var result = new List<ChatMessage>();
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Id,Author,Content,SuggestedReply,IsReplied,CreatedAt FROM ChatMessages ORDER BY Id DESC LIMIT $limit";
        command.Parameters.AddWithValue("$limit", limit);
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            result.Add(new ChatMessage
            {
                Id = reader.GetInt64(0),
                Author = reader.GetString(1),
                Content = reader.GetString(2),
                SuggestedReply = reader.GetString(3),
                IsReplied = reader.GetInt32(4) != 0,
                CreatedAt = DateTime.TryParse(reader.GetString(5), out var c) ? c : DateTime.MinValue
            });
        }
        return result;
    }

    /// <summary>Delete one stored chat message (its saved responses cascade).</summary>
    public void DeleteChatMessage(long id)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM ChatMessages WHERE Id=$id";
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }

    // ================= V2: AI JOBS =================

    public long CreateAiJob(string jobType, string title)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO AIJobs(JobType,Title,Status,CreatedAt) VALUES($type,$title,'Running',$created)";
        command.Parameters.AddWithValue("$type", jobType);
        command.Parameters.AddWithValue("$title", title);
        command.Parameters.AddWithValue("$created", Now());
        command.ExecuteNonQuery();
        return LastInsertRowId(connection);
    }

    public void CompleteAiJob(long jobId, string outputPath)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE AIJobs SET Status='Done',OutputPath=$path,FinishedAt=$finished WHERE Id=$id";
        command.Parameters.AddWithValue("$path", outputPath);
        command.Parameters.AddWithValue("$finished", Now());
        command.Parameters.AddWithValue("$id", jobId);
        command.ExecuteNonQuery();
    }

    public void FailAiJob(long jobId, string error)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE AIJobs SET Status='Failed',Error=$error,FinishedAt=$finished WHERE Id=$id";
        command.Parameters.AddWithValue("$error", error);
        command.Parameters.AddWithValue("$finished", Now());
        command.Parameters.AddWithValue("$id", jobId);
        command.ExecuteNonQuery();
    }

    public List<AiJob> GetAiJobs(int limit = 50)
    {
        var result = new List<AiJob>();
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Id,JobType,Title,OutputPath,Status,Error,CreatedAt,FinishedAt FROM AIJobs ORDER BY Id DESC LIMIT $limit";
        command.Parameters.AddWithValue("$limit", limit);
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            result.Add(new AiJob
            {
                Id = reader.GetInt64(0),
                JobType = reader.GetString(1),
                Title = reader.GetString(2),
                OutputPath = reader.GetString(3),
                Status = reader.GetString(4),
                Error = reader.GetString(5),
                CreatedAt = DateTime.TryParse(reader.GetString(6), out var c) ? c : DateTime.MinValue,
                FinishedAt = reader.IsDBNull(7) ? null : (DateTime.TryParse(reader.GetString(7), out var f) ? f : null)
            });
        }
        return result;
    }

    // ================= BACKUP / RESTORE (G3-23) =================

    /// <summary>Copy the live database file to <paramref name="destinationPath"/>.</summary>
    public void BackupDatabase(string destinationPath)
    {
        if (!File.Exists(_dbPath)) throw new FileNotFoundException("Chưa có file database để sao lưu.", _dbPath);
        string? folder = Path.GetDirectoryName(destinationPath);
        if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
        SqliteConnection.ClearAllPools();
        File.Copy(_dbPath, destinationPath, overwrite: true);
    }

    /// <summary>
    /// Replace the live database with a backup file, then re-run schema
    /// creation/migration so an older backup still works with this version.
    /// </summary>
    public void RestoreDatabase(string sourcePath)
    {
        if (!File.Exists(sourcePath)) throw new FileNotFoundException("Không tìm thấy file backup để khôi phục.", sourcePath);
        SqliteConnection.ClearAllPools();
        File.Copy(sourcePath, _dbPath, overwrite: true);
        Initialize();
    }
}
