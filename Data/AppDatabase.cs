using AutoLiveStudioV1.Models;
using Microsoft.Data.Sqlite;
using System.IO;

namespace AutoLiveStudioV1.Data;

public sealed class AppDatabase
{
    private readonly string _connectionString;

    public AppDatabase()
    {
        string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AutoLiveStudio");
        Directory.CreateDirectory(folder);
        string dbPath = Path.Combine(folder, "autolive.db");
        _connectionString = new SqliteConnectionStringBuilder { DataSource = dbPath }.ToString();
        Initialize();
    }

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
";
        command.ExecuteNonQuery();
    }

    public List<Product> GetProducts()
    {
        var result = new List<Product>();
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Id, Name, Price, Description, FrequentlyAskedQuestions FROM Products ORDER BY Id DESC";
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            result.Add(new Product
            {
                Id = reader.GetInt64(0), Name = reader.GetString(1), Price = Convert.ToDecimal(reader.GetDouble(2)),
                Description = reader.GetString(3), FrequentlyAskedQuestions = reader.GetString(4)
            });
        }
        return result;
    }

    public void SaveProduct(Product product)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        if (product.Id == 0)
        {
            command.CommandText = "INSERT INTO Products(Name,Price,Description,FrequentlyAskedQuestions) VALUES($name,$price,$description,$faq)";
        }
        else
        {
            command.CommandText = "UPDATE Products SET Name=$name,Price=$price,Description=$description, FrequentlyAskedQuestions=$faq WHERE Id=$id";
            command.Parameters.AddWithValue("$id", product.Id);
        }
        command.Parameters.AddWithValue("$name", product.Name);
        command.Parameters.AddWithValue("$price", product.Price);
        command.Parameters.AddWithValue("$description", product.Description);
        command.Parameters.AddWithValue("$faq", product.FrequentlyAskedQuestions);
        command.ExecuteNonQuery();
    }

    public void DeleteProduct(long id)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM Products WHERE Id=$id";
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }

    public List<MediaItem> GetMediaItems()
    {
        var result = new List<MediaItem>();
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Id,Title,FilePath,MediaType FROM MediaItems ORDER BY Id DESC";
        using var reader = command.ExecuteReader();
        while (reader.Read()) result.Add(new MediaItem { Id = reader.GetInt64(0), Title = reader.GetString(1), FilePath = reader.GetString(2), MediaType = reader.GetString(3) });
        return result;
    }

    public void AddMedia(MediaItem item)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO MediaItems(Title,FilePath,MediaType) VALUES($title,$path,$type)";
        command.Parameters.AddWithValue("$title", item.Title);
        command.Parameters.AddWithValue("$path", item.FilePath);
        command.Parameters.AddWithValue("$type", item.MediaType);
        command.ExecuteNonQuery();
    }

    public void SaveScript(string title, string body)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO Scripts(Title,Body,CreatedAt) VALUES($title,$body,$created)";
        command.Parameters.AddWithValue("$title", title);
        command.Parameters.AddWithValue("$body", body);
        command.Parameters.AddWithValue("$created", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        command.ExecuteNonQuery();
    }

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
            command.Parameters.AddWithValue("$created", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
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
        command.Parameters.AddWithValue("$updated", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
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
        command.Parameters.AddWithValue("$created", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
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
}
