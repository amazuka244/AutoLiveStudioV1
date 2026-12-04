using System.IO;
using System.Speech.Synthesis;

namespace AutoLiveStudioV1.Services;

/// <summary>
/// Text-to-speech using the voices already installed in Windows
/// (System.Speech). This is the V2 first TTS engine: free, fully offline,
/// no API key and no third-party licence to buy. The engine sits behind
/// this class so a cloud TTS provider can replace it later (G10) without
/// touching the UI. Vietnamese output needs a Vietnamese voice installed
/// in Windows Settings &gt; Speech; otherwise the default voice is used.
/// </summary>
public sealed class TtsService
{
    /// <summary>Names of the speech voices installed on this machine (empty on failure).</summary>
    public List<string> GetInstalledVoiceNames()
    {
        var names = new List<string>();
        try
        {
            using var synth = new SpeechSynthesizer();
            foreach (var voice in synth.GetInstalledVoices())
            {
                if (voice.Enabled) names.Add(voice.VoiceInfo.Name);
            }
        }
        catch (Exception) { /* No speech platform: the UI shows the hint text instead. */ }
        return names;
    }

    /// <summary>
    /// Speak text immediately through the default audio output (used for
    /// live replies on stream). Fire-and-forget async synthesis; callers
    /// serialize calls themselves when they need a queue.
    /// </summary>
    public void SpeakLive(string text, string? voiceName, int rate, int volume)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        var synth = new SpeechSynthesizer();
        if (!string.IsNullOrWhiteSpace(voiceName))
        {
            try { synth.SelectVoice(voiceName); } catch (Exception) { /* Default voice. */ }
        }
        synth.Rate = Math.Clamp(rate, -10, 10);
        synth.Volume = Math.Clamp(volume, 0, 100);
        synth.SetOutputToDefaultAudioDevice();
        synth.SpeakCompleted += (_, _) => synth.Dispose();
        synth.SpeakAsync(text);
    }

    /// <summary>
    /// Synthesize <paramref name="text"/> to a WAV file. Blocking — callers
    /// must run this on a background thread.
    /// </summary>
    public void SynthesizeToWaveFile(string text, string outputPath, string? voiceName, int rate, int volume)
    {
        if (string.IsNullOrWhiteSpace(text)) throw new ArgumentException("Chưa có nội dung để đọc.");
        string? folder = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);

        using var synth = new SpeechSynthesizer();
        if (!string.IsNullOrWhiteSpace(voiceName))
        {
            try { synth.SelectVoice(voiceName); }
            catch (Exception) { /* Voice removed since listing: fall back to the default voice. */ }
        }
        synth.Rate = Math.Clamp(rate, -10, 10);
        synth.Volume = Math.Clamp(volume, 0, 100);
        synth.SetOutputToWaveFile(outputPath);
        synth.Speak(text);
        synth.SetOutputToNull();
    }
}
