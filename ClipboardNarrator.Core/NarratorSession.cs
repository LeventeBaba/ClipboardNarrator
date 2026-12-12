namespace ClipboardNarrator;

public sealed class NarratorSession : IDisposable
{
    public const string SampleText = "Ez egy próba a felolvasóhang ellenőrzésére.";
    private readonly object speechLock = new();
    private readonly SettingsStore store = new(DataDirectory, AppContext.BaseDirectory);
    private readonly SpeechEngine speech;
    private SpeechConfiguration settings;
    private ImportedDictionary dictionary;
    private ClipboardMonitor? monitor;
    private string? lastClipboardText;

    public NarratorSession()
    {
        settings = store.Load();
        store.PrepareDictionary(settings);
        dictionary = store.LoadDictionary(settings);
        speech = new SpeechEngine();
        speech.ReportError += ReportSpeechError;
    }

    public static string DataDirectory { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ClipboardNarrator");

    public IReadOnlyList<SpeechVoice> Voices => speech.Voices;
    public SpeechConfiguration Settings => Volatile.Read(ref settings);
    public bool RequiresSetup => !Settings.SetupCompleted || !Voices.Any(voice =>
        string.Equals(voice.Name, Settings.BaseVoiceName, StringComparison.OrdinalIgnoreCase));
    public string DictionaryPath => store.GetDictionaryPath(Settings);
    public string DictionaryStatus
    {
        get
        {
            var current = Volatile.Read(ref dictionary);
            return current.Error ?? $"Betöltött szótárelemek: {current.Entries.Length}";
        }
    }

    public event Action<string>? ErrorOccurred;

    public void Start() => Apply(Settings, save: false);

    public void SaveSettings(SpeechConfiguration updated) =>
        Apply(updated with { SetupCompleted = true }, save: true);

    public void ReadTest(string? text, SpeechConfiguration? preview = null)
    {
        var current = preview ?? Settings;
        var sample = string.IsNullOrWhiteSpace(text) ? SampleText : text;
        lock (speechLock)
        {
            speech.Speak(TextPreprocessor.Preprocess(sample, current.TextractorMetadataCleanupEnabled),
                current, dictionary);
        }
    }

    public void StopSpeaking()
    {
        lock (speechLock)
        {
            speech.Stop();
        }
    }

    public void SaveOverride(PhraseVoiceOverride entry, PhraseVoiceOverride? previous = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(entry.Term);
        var term = entry.Term.Trim();
        var current = Settings;
        var entries = current.ExplicitOverrides.Where(item =>
            item != previous && !item.Term.Equals(term, StringComparison.OrdinalIgnoreCase));
        SaveSettings(current with
        {
            ExplicitOverrides = entries.Append(entry with { Term = term })
                .OrderByDescending(item => item.Term.Length)
                .ThenBy(item => item.Term, StringComparer.OrdinalIgnoreCase)
                .ToArray()
        });
    }

    public void RemoveOverride(PhraseVoiceOverride entry)
    {
        var current = Settings;
        SaveSettings(current with { ExplicitOverrides = current.ExplicitOverrides.Where(item => item != entry).ToArray() });
    }

    public void ReloadDictionary() => Volatile.Write(ref dictionary, store.LoadDictionary(Settings));

    public void ImportDictionary(string path) => Volatile.Write(ref dictionary, store.ImportDictionary(Settings, path));

    public void Dispose()
    {
        var active = monitor;
        lock (speechLock)
        {
            monitor = null;
        }

        active?.Dispose();
        speech.ReportError -= ReportSpeechError;
        speech.Dispose();
    }

    private void Apply(SpeechConfiguration updated, bool save)
    {
        if (!Voices.Any(voice => string.Equals(voice.Name, updated.BaseVoiceName, StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException("Válassz egy telepített felolvasóhangot.");
        }

        ClipboardMonitor? starting = null;
        ClipboardMonitor? stopping = null;
        try
        {
            if (updated.ClipboardReadingEnabled && monitor is null)
            {
                starting = new ClipboardMonitor(() => Settings, ReadClipboard, ReportSpeechError);
            }

            if (save)
            {
                store.Save(updated);
            }

            lock (speechLock)
            {
                Volatile.Write(ref settings, updated);
                if (!updated.ClipboardReadingEnabled && monitor is not null)
                {
                    stopping = monitor;
                    monitor = null;
                    speech.Stop();
                }
                else if (starting is not null)
                {
                    lastClipboardText = null;
                    monitor = starting;
                    monitor.ReadCurrentText();
                    starting = null;
                }
            }
        }
        finally
        {
            stopping?.Dispose();
            starting?.Dispose();
        }
    }

    private void ReadClipboard(ClipboardMonitor source, string text)
    {
        try
        {
            lock (speechLock)
            {
                if (monitor != source)
                {
                    return;
                }

                var current = Settings;
                var processed = TextPreprocessor.Preprocess(text, current.TextractorMetadataCleanupEnabled);
                if (processed.Length != 0 && !string.Equals(lastClipboardText, processed, StringComparison.Ordinal))
                {
                    speech.Speak(processed, current, Volatile.Read(ref dictionary));
                    lastClipboardText = processed;
                }
            }
        }
        catch (Exception ex)
        {
            ReportSpeechError(ex.Message);
        }
    }

    private void ReportSpeechError(string message) => ErrorOccurred?.Invoke($"Felolvasási hiba. {message}");
}
