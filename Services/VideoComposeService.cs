using System.Diagnostics;
using System.IO;

namespace AutoLiveStudioV1.Services;

/// <summary>
/// Combines a visual (still image or muted video) with a narration audio
/// file into a single MP4 "avatar video" using ffmpeg, when ffmpeg is
/// available on the machine. This is the V2 offline compose step: the
/// output is a normal media file that flows through the existing media
/// library, playlists and OBS pipeline.
/// </summary>
public sealed class VideoComposeService
{
    private static readonly string[] ImageExtensions = { ".jpg", ".jpeg", ".png", ".webp", ".bmp" };

    /// <summary>Resolve the ffmpeg executable: explicit path first, then PATH lookup.</summary>
    public string? ResolveFfmpegPath(string? configuredPath)
    {
        if (!string.IsNullOrWhiteSpace(configuredPath) && File.Exists(configuredPath))
            return configuredPath;
        string? pathEnv = Environment.GetEnvironmentVariable("PATH");
        if (pathEnv != null)
        {
            foreach (string dir in pathEnv.Split(Path.PathSeparator))
            {
                string candidate = Path.Combine(dir.Trim(), "ffmpeg.exe");
                if (File.Exists(candidate)) return candidate;
            }
        }
        return null;
    }

    /// <summary>
    /// Compose visual + audio into <paramref name="outputPath"/> (MP4, 1080x1920
    /// vertical-friendly scale/pad is NOT forced — the source aspect is kept).
    /// Blocking — callers must run this on a background thread.
    /// </summary>
    public void Compose(string ffmpegPath, string visualPath, string audioPath, string outputPath)
    {
        if (!File.Exists(visualPath)) throw new FileNotFoundException("Không tìm thấy file hình/video nền.", visualPath);
        if (!File.Exists(audioPath)) throw new FileNotFoundException("Không tìm thấy file âm thanh.", audioPath);
        string? folder = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);

        bool isImage = ImageExtensions.Contains(Path.GetExtension(visualPath).ToLowerInvariant());
        string args = isImage
            ? $"-y -loop 1 -i \"{visualPath}\" -i \"{audioPath}\" -c:v libx264 -tune stillimage -pix_fmt yuv420p -c:a aac -shortest \"{outputPath}\""
            : $"-y -i \"{visualPath}\" -i \"{audioPath}\" -map 0:v:0 -map 1:a:0 -c:v libx264 -pix_fmt yuv420p -c:a aac -shortest \"{outputPath}\"";

        var start = new ProcessStartInfo
        {
            FileName = ffmpegPath,
            Arguments = args,
            UseShellExecute = false,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Không khởi động được ffmpeg.");
        string stderr = process.StandardError.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0 || !File.Exists(outputPath))
        {
            string tail = stderr.Length > 600 ? stderr[^600..] : stderr;
            throw new InvalidOperationException("ffmpeg ghép video thất bại: " + tail.Trim());
        }
    }
}
