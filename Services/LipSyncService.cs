using System.Diagnostics;
using System.IO;

namespace AutoLiveStudioV1.Services;

/// <summary>
/// Lip-sync step of the avatar pipeline: runs a locally installed
/// SadTalker (open-source, free) with the portrait image + the TTS WAV and
/// returns the talking-head MP4 it produces. SadTalker is an external tool
/// the user installs once (github.com/OpenTalker/SadTalker); the app only
/// shells out to its inference.py, exactly like it shells out to ffmpeg.
/// When SadTalker is not configured the pipeline falls back to the ffmpeg
/// compose step, so the user still gets a video — just without lip motion.
/// </summary>
public sealed class LipSyncService
{
    /// <summary>True when the folder holds SadTalker's inference.py and a python exe resolves.</summary>
    public bool IsConfigured(string? toolDir, string? pythonPath, out string resolvedPython)
    {
        resolvedPython = "";
        if (string.IsNullOrWhiteSpace(toolDir) || !File.Exists(Path.Combine(toolDir, "inference.py"))) return false;
        if (!string.IsNullOrWhiteSpace(pythonPath) && File.Exists(pythonPath)) { resolvedPython = pythonPath; return true; }
        string? pathEnv = Environment.GetEnvironmentVariable("PATH");
        if (pathEnv != null)
        {
            foreach (string dir in pathEnv.Split(Path.PathSeparator))
            {
                string candidate = Path.Combine(dir.Trim(), "python.exe");
                if (File.Exists(candidate)) { resolvedPython = candidate; return true; }
            }
        }
        return false;
    }

    /// <summary>
    /// Run SadTalker. Blocking and slow (minutes on CPU) — callers must run
    /// this on a background thread. Returns the produced MP4 path.
    /// </summary>
    public string Generate(string toolDir, string pythonPath, string portraitPath, string audioPath, string outputFolder)
    {
        if (!File.Exists(portraitPath)) throw new FileNotFoundException("Không tìm thấy ảnh chân dung avatar.", portraitPath);
        if (!File.Exists(audioPath)) throw new FileNotFoundException("Không tìm thấy file giọng đọc.", audioPath);
        Directory.CreateDirectory(outputFolder);
        string resultDir = Path.Combine(outputFolder, "sadtalker_" + DateTime.Now.ToString("yyyyMMddHHmmss"));
        Directory.CreateDirectory(resultDir);
        DateTime startedAt = DateTime.Now.AddSeconds(-2);

        var start = new ProcessStartInfo
        {
            FileName = pythonPath,
            WorkingDirectory = toolDir,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        start.ArgumentList.Add("inference.py");
        start.ArgumentList.Add("--driven_audio"); start.ArgumentList.Add(audioPath);
        start.ArgumentList.Add("--source_image"); start.ArgumentList.Add(portraitPath);
        start.ArgumentList.Add("--result_dir"); start.ArgumentList.Add(resultDir);
        start.ArgumentList.Add("--still");
        start.ArgumentList.Add("--preprocess"); start.ArgumentList.Add("full");

        using var process = Process.Start(start) ?? throw new InvalidOperationException("Không khởi động được SadTalker (python).");
        string stderr = process.StandardError.ReadToEnd();
        process.StandardOutput.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0)
            throw new InvalidOperationException("SadTalker chạy lỗi. Chi tiết cuối log: " + Tail(stderr, 600));

        string? produced = Directory.EnumerateFiles(resultDir, "*.mp4", SearchOption.AllDirectories)
            .Select(f => new FileInfo(f))
            .Where(f => f.LastWriteTime >= startedAt)
            .OrderByDescending(f => f.LastWriteTime)
            .FirstOrDefault()?.FullName;
        if (produced == null)
            throw new InvalidOperationException("SadTalker chạy xong nhưng không thấy file MP4 kết quả trong: " + resultDir);
        return produced;
    }

    private static string Tail(string text, int maxChars)
        => string.IsNullOrEmpty(text) ? "" : text.Length <= maxChars ? text : text[^maxChars..];
}
