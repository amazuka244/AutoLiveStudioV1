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

    private static readonly string[] VideoExtensions = { ".mp4", ".mov", ".avi", ".mkv", ".webm" };

    /// <summary>True when the source path is a video file rather than a still image.</summary>
    public static bool IsVideoSource(string path) => VideoExtensions.Contains(Path.GetExtension(path).ToLowerInvariant());

    /// <summary>Duration of a PCM WAV file in seconds, read from its header (0 when unreadable).</summary>
    public static double GetWavDurationSeconds(string wavPath)
    {
        try
        {
            using var stream = File.OpenRead(wavPath);
            byte[] header = new byte[44];
            if (stream.Read(header, 0, 44) < 44) return 0;
            int byteRate = BitConverter.ToInt32(header, 28);
            if (byteRate <= 0) return 0;
            return (double)(stream.Length - 44) / byteRate;
        }
        catch (Exception) { return 0; }
    }

    /// <summary>
    /// Loop a source video with ffmpeg so it covers the audio length
    /// (SadTalker follows the source video's motion; a too-short source
    /// would cut the speech). Returns the looped file, or null when ffmpeg
    /// is unavailable / fails — the caller then uses the original video.
    /// </summary>
    public string? LoopVideoToDuration(string? ffmpegPath, string videoPath, double seconds, string workFolder)
    {
        if (string.IsNullOrWhiteSpace(ffmpegPath) || seconds <= 0) return null;
        Directory.CreateDirectory(workFolder);
        string output = Path.Combine(workFolder, "source_looped.mp4");
        var start = new ProcessStartInfo
        {
            FileName = ffmpegPath,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        start.ArgumentList.Add("-y");
        start.ArgumentList.Add("-stream_loop"); start.ArgumentList.Add("-1");
        start.ArgumentList.Add("-i"); start.ArgumentList.Add(videoPath);
        start.ArgumentList.Add("-t"); start.ArgumentList.Add((seconds + 1).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture));
        start.ArgumentList.Add("-c"); start.ArgumentList.Add("copy");
        start.ArgumentList.Add(output);
        using var process = Process.Start(start);
        if (process == null) return null;
        process.StandardError.ReadToEnd();
        process.WaitForExit();
        return process.ExitCode == 0 && File.Exists(output) ? output : null;
    }

    /// <summary>
    /// Run SadTalker. The source may be a still portrait image OR a model
    /// video: with a video source SadTalker re-animates the person in the
    /// video (their own head motion/expressions) with the new audio's lip
    /// movement. Blocking and slow (minutes on CPU) — callers must run this
    /// on a background thread. Returns the produced MP4 path.
    /// <paramref name="ffmpegPath"/> is used only to loop a short source
    /// video up to the audio length.
    /// </summary>
    public string Generate(string toolDir, string pythonPath, string sourcePath, string audioPath, string outputFolder, string? ffmpegPath = null)
    {
        if (!File.Exists(sourcePath)) throw new FileNotFoundException("Không tìm thấy ảnh/video nguồn nhân vật.", sourcePath);
        if (!File.Exists(audioPath)) throw new FileNotFoundException("Không tìm thấy file giọng đọc.", audioPath);
        Directory.CreateDirectory(outputFolder);
        string resultDir = Path.Combine(outputFolder, "sadtalker_" + DateTime.Now.ToString("yyyyMMddHHmmss"));
        Directory.CreateDirectory(resultDir);
        DateTime startedAt = DateTime.Now.AddSeconds(-2);

        bool isVideo = IsVideoSource(sourcePath);
        string effectiveSource = sourcePath;
        if (isVideo)
        {
            double audioSeconds = GetWavDurationSeconds(audioPath);
            // Looped copy lives OUTSIDE resultDir so it can never be mistaken
            // for SadTalker's own output when the result is picked up.
            string? looped = LoopVideoToDuration(ffmpegPath, sourcePath, audioSeconds, Path.Combine(outputFolder, "looped_source"));
            if (looped != null) effectiveSource = looped;
        }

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
        start.ArgumentList.Add("--source_image"); start.ArgumentList.Add(effectiveSource);
        start.ArgumentList.Add("--result_dir"); start.ArgumentList.Add(resultDir);
        // --still pins the head pose for still photos; a video source keeps
        // its own motion, so the flag is only passed for images.
        if (!isVideo) start.ArgumentList.Add("--still");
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
