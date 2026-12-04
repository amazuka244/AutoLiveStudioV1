using AutoLiveStudioV1.Models;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.IO;

namespace AutoLiveStudioV1.Services;

// OBS WebSocket v5 client. Requires OBS WebSocket server enabled in OBS.
public sealed class ObsWebSocketClient : IAsyncDisposable
{
    private ClientWebSocket? _socket;
    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private int _requestId;
    public bool IsConnected => _socket?.State == WebSocketState.Open;

    public async Task ConnectAsync(string url, string password, CancellationToken cancellationToken = default)
    {
        await DisconnectAsync();
        _socket = new ClientWebSocket();
        await _socket.ConnectAsync(new Uri(url), cancellationToken);
        using JsonDocument hello = await ReceiveJsonAsync(cancellationToken);
        JsonElement helloData = hello.RootElement.GetProperty("d");
        int rpcVersion = helloData.GetProperty("rpcVersion").GetInt32();
        string? authentication = null;
        if (helloData.TryGetProperty("authentication", out JsonElement auth))
        {
            string salt = auth.GetProperty("salt").GetString() ?? "";
            string challenge = auth.GetProperty("challenge").GetString() ?? "";
            string secret = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(password + salt)));
            authentication = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(secret + challenge)));
        }

        var identifyData = new Dictionary<string, object?> { ["rpcVersion"] = rpcVersion, ["eventSubscriptions"] = 0 };
        if (authentication != null) identifyData["authentication"] = authentication;
        await SendJsonAsync(new { op = 1, d = identifyData }, cancellationToken);
        using JsonDocument identified = await ReceiveJsonAsync(cancellationToken);
        if (identified.RootElement.GetProperty("op").GetInt32() != 2)
            throw new InvalidOperationException("OBS không xác nhận kết nối. Kiểm tra mật khẩu và phiên bản WebSocket.");
    }

    public async Task<JsonElement> RequestAsync(string requestType, object? requestData = null, CancellationToken cancellationToken = default)
    {
        if (!IsConnected) throw new InvalidOperationException("Chưa kết nối OBS.");
        string id = Interlocked.Increment(ref _requestId).ToString();
        await SendJsonAsync(new { op = 6, d = new { requestType, requestId = id, requestData = requestData ?? new { } } }, cancellationToken);
        while (true)
        {
            using JsonDocument response = await ReceiveJsonAsync(cancellationToken);
            JsonElement root = response.RootElement;
            if (root.GetProperty("op").GetInt32() != 7) continue;
            JsonElement data = root.GetProperty("d");
            if (data.GetProperty("requestId").GetString() != id) continue;
            JsonElement status = data.GetProperty("requestStatus");
            if (!status.GetProperty("result").GetBoolean())
            {
                string comment = status.TryGetProperty("comment", out var c) ? c.GetString() ?? "" : "";
                throw new InvalidOperationException($"OBS {requestType} thất bại: {comment}");
            }
            return data.TryGetProperty("responseData", out var result) ? result.Clone() : default;
        }
    }

    public async Task SetMediaFileAsync(string inputName, string filePath, CancellationToken cancellationToken = default)
    {
        await RequestAsync("SetInputSettings", new
        {
            inputName,
            inputSettings = new { local_file = filePath, is_local_file = true, looping = true, restart_on_activate = true },
            overlay = true
        }, cancellationToken);
        await RequestAsync("TriggerMediaInputAction", new { inputName, mediaAction = "OBS_WEBSOCKET_MEDIA_INPUT_ACTION_RESTART" }, cancellationToken);
    }

    public Task StartStreamAsync(CancellationToken cancellationToken = default) => RequestAsync("StartStream", null, cancellationToken);
    public Task StopStreamAsync(CancellationToken cancellationToken = default) => RequestAsync("StopStream", null, cancellationToken);

    public async Task<bool> GetStreamStatusAsync(CancellationToken cancellationToken = default)
    {
        JsonElement data = await RequestAsync("GetStreamStatus", null, cancellationToken);
        return data.TryGetProperty("outputActive", out var active) && active.GetBoolean();
    }

    /// <summary>Detailed stream statistics for V2 quality monitoring.</summary>
    public async Task<StreamStats> GetStreamStatsAsync(CancellationToken cancellationToken = default)
    {
        JsonElement data = await RequestAsync("GetStreamStatus", null, cancellationToken);
        var stats = new StreamStats
        {
            Active = data.TryGetProperty("outputActive", out var active) && active.GetBoolean()
        };
        if (data.TryGetProperty("outputDuration", out var d) && d.ValueKind == JsonValueKind.Number) stats.DurationMs = d.GetInt64();
        if (data.TryGetProperty("outputTotalFrames", out var tf) && tf.ValueKind == JsonValueKind.Number) stats.TotalFrames = tf.GetInt64();
        if (data.TryGetProperty("outputSkippedFrames", out var sf) && sf.ValueKind == JsonValueKind.Number) stats.SkippedFrames = sf.GetInt64();
        if (data.TryGetProperty("outputCongestion", out var cg) && cg.ValueKind == JsonValueKind.Number) stats.Congestion = cg.GetDouble();
        if (data.TryGetProperty("outputBytes", out var b) && b.ValueKind == JsonValueKind.Number) stats.Bytes = b.GetInt64();
        return stats;
    }

    /// <summary>Scene names in the current OBS scene collection (G6-15).</summary>
    public async Task<List<string>> GetSceneListAsync(CancellationToken cancellationToken = default)
    {
        var result = new List<string>();
        JsonElement data = await RequestAsync("GetSceneList", null, cancellationToken);
        if (data.TryGetProperty("scenes", out var scenes) && scenes.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement scene in scenes.EnumerateArray())
            {
                if (scene.TryGetProperty("sceneName", out var name) && name.GetString() is string value)
                    result.Add(value);
            }
        }
        return result;
    }

    /// <summary>Name of the scene currently on OBS program output, or "" (G6-16).</summary>
    public async Task<string> GetCurrentProgramSceneAsync(CancellationToken cancellationToken = default)
    {
        JsonElement data = await RequestAsync("GetCurrentProgramScene", null, cancellationToken);
        return data.TryGetProperty("currentProgramSceneName", out var name) ? name.GetString() ?? "" : "";
    }

    public async Task<bool> InputExistsAsync(string inputName, CancellationToken cancellationToken = default)
    {
        JsonElement data = await RequestAsync("GetInputList", null, cancellationToken);
        if (!data.TryGetProperty("inputs", out var inputs) || inputs.ValueKind != JsonValueKind.Array) return false;
        foreach (JsonElement input in inputs.EnumerateArray())
        {
            if (input.TryGetProperty("inputName", out var name) && name.GetString() == inputName) return true;
        }
        return false;
    }

    public async Task<(string State, long DurationMs, long CursorMs)> GetMediaInputStatusAsync(string inputName, CancellationToken cancellationToken = default)
    {
        JsonElement data = await RequestAsync("GetMediaInputStatus", new { inputName }, cancellationToken);
        string state = data.TryGetProperty("mediaState", out var s) ? s.GetString() ?? "" : "";
        long duration = data.TryGetProperty("mediaDuration", out var d) && d.ValueKind == JsonValueKind.Number ? d.GetInt64() : 0;
        long cursor = data.TryGetProperty("mediaCursor", out var c) && c.ValueKind == JsonValueKind.Number ? c.GetInt64() : 0;
        return (state, duration, cursor);
    }

    public Task PauseMediaAsync(string inputName, CancellationToken cancellationToken = default)
        => RequestAsync("TriggerMediaInputAction", new { inputName, mediaAction = "OBS_WEBSOCKET_MEDIA_INPUT_ACTION_PAUSE" }, cancellationToken);

    public Task PlayMediaAsync(string inputName, CancellationToken cancellationToken = default)
        => RequestAsync("TriggerMediaInputAction", new { inputName, mediaAction = "OBS_WEBSOCKET_MEDIA_INPUT_ACTION_PLAY" }, cancellationToken);

    public Task StopMediaAsync(string inputName, CancellationToken cancellationToken = default)
        => RequestAsync("TriggerMediaInputAction", new { inputName, mediaAction = "OBS_WEBSOCKET_MEDIA_INPUT_ACTION_STOP" }, cancellationToken);

    private async Task SendJsonAsync(object value, CancellationToken cancellationToken)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value));
        await _sendLock.WaitAsync(cancellationToken);
        try { await _socket!.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, cancellationToken); }
        finally { _sendLock.Release(); }
    }

    private async Task<JsonDocument> ReceiveJsonAsync(CancellationToken cancellationToken)
    {
        if (_socket == null) throw new InvalidOperationException("WebSocket chưa được tạo.");
        using var stream = new MemoryStream();
        byte[] buffer = new byte[8192];
        WebSocketReceiveResult result;
        do
        {
            result = await _socket.ReceiveAsync(new ArraySegment<byte>(buffer), cancellationToken);
            if (result.MessageType == WebSocketMessageType.Close) throw new WebSocketException("OBS đã đóng kết nối.");
            stream.Write(buffer, 0, result.Count);
        } while (!result.EndOfMessage);
        return JsonDocument.Parse(stream.ToArray());
    }

    public async Task DisconnectAsync()
    {
        if (_socket != null)
        {
            try { if (_socket.State == WebSocketState.Open) await _socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "Closing", CancellationToken.None); }
            catch { }
            _socket.Dispose();
            _socket = null;
        }
    }

    public async ValueTask DisposeAsync()
    {
        await DisconnectAsync();
        _sendLock.Dispose();
    }
}
