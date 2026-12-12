using System.Speech.Synthesis;

namespace ClipboardNarrator;

internal sealed class SpeechEngine : IDisposable
{
    private readonly SpeechSynthesizer synthesizer = new();

    public SpeechEngine()
    {
        try
        {
            Voices = synthesizer.GetInstalledVoices()
                .Where(voice => voice.Enabled)
                .Select(voice => new SpeechVoice(voice.VoiceInfo.Name, voice.VoiceInfo.Culture))
                .OrderBy(voice => voice.Culture.DisplayName)
                .ThenBy(voice => voice.Name)
                .ToArray();

            synthesizer.SetOutputToDefaultAudioDevice();
            synthesizer.SpeakCompleted += (_, args) =>
            {
                if (args.Error is { } error && !args.Cancelled)
                {
                    ReportError?.Invoke(error.Message);
                }
            };
        }
        catch
        {
            synthesizer.Dispose();
            throw;
        }
    }

    public IReadOnlyList<SpeechVoice> Voices { get; }
    public event Action<string>? ReportError;

    public void Speak(string text, SpeechConfiguration settings, ImportedDictionary dictionary)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        var baseVoice = Voices.FirstOrDefault(voice =>
            string.Equals(settings.BaseVoiceName, voice.Name, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException("Válassz egy telepített felolvasóhangot.");

        var segments = TextSegmenter.BuildSegments(text, settings, Voices, dictionary.Entries);
        var prompt = new PromptBuilder(baseVoice.Culture);
        foreach (var segment in segments)
        {
            if (string.IsNullOrWhiteSpace(segment.Text))
            {
                prompt.AppendText(segment.Text);
                continue;
            }

            prompt.StartVoice(segment.VoiceName ?? baseVoice.Name);
            prompt.AppendText(segment.Text);
            prompt.EndVoice();
        }

        Stop();
        synthesizer.Rate = settings.Rate;
        synthesizer.Volume = settings.Volume;
        synthesizer.SpeakAsync(prompt);
    }

    public void Stop() => synthesizer.SpeakAsyncCancelAll();

    public void Dispose() => synthesizer.Dispose();
}
