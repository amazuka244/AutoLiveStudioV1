using System.Diagnostics;
using System.IO;
using System.Text.Json;

namespace AutoLiveStudioV1.Services;

/// <summary>One live comment received from the reader sidecar.</summary>
public sealed record LiveComment(string Author, string Content, DateTime ReceivedAt);

/// <summary>
/// Reads comments from a TikTok LIVE room in near real time by running the
/// bundled Python sidecar (tools/live_comment_reader.py, TikTokLive library)
/// and parsing its JSON-lines output. The sidecar listens to the room's
/// PUBLIC chat feed — the same mechanism streamer chat-reader tools use.
///
/// Honest scope, stated in the UI as well:
/// - This is NOT an official TikTok API (TikTok grants no live-comment API
///   to normal accounts); TikTok can change the feed and break it.
/// - Read-only: no login, no cookie, nothing is posted back to TikTok.
///   Auto-REPLIES are generated locally and spoken on the stream by TTS
///   (AI-host style) and/or shown on screen — the app never auto-posts
///   text comments as the account, which would need session automation
///   and risks the account.
/// </summary>
public sealed class LiveCommentService : IDisposable
{
    private Process? _process;

    public event Action<LiveComment>? CommentReceived;
    public event Action<string>? StatusChanged;
    public event Action<string>? ErrorOccurred;

    public bool IsRunning => _process is { HasExited: false };

    /// <summary>Locate tools/live_comment_reader.py next to the exe or in the working folder.</summary>
    public static string? FindReaderScript()
    {
        string[] candidates =
        {
            Path.Combine(AppContext.BaseDirectory, "tools", "live_comment_reader.py"),
            Path.Combine(Environment.CurrentDirectory, "tools", "live_comment_reader.py"),
            Path.Combine(AppContext.BaseDirectory, "live_comment_reader.py")
        };
        return candidates.FirstOrDefault(File.Exists);
    }

    public void Start(string pythonPath, string scriptPath, string uniqueId, string? signApiKey)
    {
        Stop();
        var start = new ProcessStartInfo
        {
            FileName = pythonPath,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            StandardOutputEncoding = System.Text.Encoding.UTF8
        };
        start.ArgumentList.Add(scriptPath);
        start.ArgumentList.Add(uniqueId);
        if (!string.IsNullOrWhiteSpace(signApiKey))
        {
            start.ArgumentList.Add("--sign-api-key");
            start.ArgumentList.Add(signApiKey);
        }
        _process = new Process { StartInfo = start, EnableRaisingEvents = true };
        _process.OutputDataReceived += (_, e) => { if (e.Data != null) HandleLine(e.Data); };
        _process.ErrorDataReceived += (_, _) => { /* Python tracebacks: surfaced via error JSON lines on stdout. */ };
        _process.Start();
        _process.BeginOutputReadLine();
        _process.BeginErrorReadLine();
        StatusChanged?.Invoke("Đã khởi động đầu đọc bình luận live.");
    }

    private void HandleLine(string line)
    {
        try
        {
            using var doc = JsonDocument.Parse(line);
            JsonElement root = doc.RootElement;
            string type = root.TryGetProperty("type", out var t) ? t.GetString() ?? "" : "";
            switch (type)
            {
                case "comment":
                    string author = root.TryGetProperty("author", out var a) ? a.GetString() ?? "" : "";
                    string content = root.TryGetProperty("content", out var c) ? c.GetString() ?? "" : "";
                    if (!string.IsNullOrWhiteSpace(content))
                        CommentReceived?.Invoke(new LiveComment(author, content, DateTime.Now));
                    break;
                case "status":
                    StatusChanged?.Invoke(root.TryGetProperty("message", out var m) ? m.GetString() ?? "" : "");
                    break;
                case "error":
                    ErrorOccurred?.Invoke(root.TryGetProperty("message", out var em) ? em.GetString() ?? "Lỗi không rõ từ đầu đọc." : "Lỗi không rõ từ đầu đọc.");
                    break;
            }
        }
        catch (JsonException)
        {
            // Non-JSON noise from the library: ignore, never crash the feed.
        }
    }

    public void Stop()
    {
        try
        {
            if (_process is { HasExited: false }) _process.Kill(entireProcessTree: true);
        }
        catch (Exception) { /* Already gone. */ }
        _process?.Dispose();
        _process = null;
    }

    public void Dispose() => Stop();
}
