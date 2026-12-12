using System.Text.Json;

namespace ClipboardNarrator;

internal sealed class SettingsStore(string directory, string previousDirectory)
{
    internal const string ConfigurationName = "speech-config.json";
    public string DirectoryPath { get; } = directory;

    public SpeechConfiguration Load()
    {
        var path = Path.Combine(DirectoryPath, ConfigurationName);
        bool usePreviousFile = !File.Exists(path);
        if (usePreviousFile)
        {
            path = Path.Combine(previousDirectory, ConfigurationName);
            if (!File.Exists(path))
            {
                return new SpeechConfiguration();
            }
        }

        try
        {
            var settings = JsonSerializer.Deserialize(File.ReadAllText(path), NarratorJsonContext.Default.SpeechConfiguration)
                ?? throw new JsonException("Üres beállításfájl.");
            return Normalize(usePreviousFile ? settings with { SetupCompleted = false } : settings);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"A beállításfájl nem olvasható: {path}\n{ex.Message}", ex);
        }
    }

    public void PrepareDictionary(SpeechConfiguration settings)
    {
        Directory.CreateDirectory(DirectoryPath);
        var path = GetDictionaryPath(settings);
        if (File.Exists(path))
        {
            return;
        }

        var previousPath = Path.Combine(previousDirectory, settings.ImportedDictionaryFileName);
        if (!settings.SetupCompleted && File.Exists(previousPath))
        {
            WriteAtomically(path, File.ReadAllText(previousPath));
        }
        else if (!settings.SetupCompleted)
        {
            WriteAtomically(path, "[]");
        }
    }

    public void Save(SpeechConfiguration settings)
    {
        Directory.CreateDirectory(DirectoryPath);
        WriteAtomically(Path.Combine(DirectoryPath, ConfigurationName),
            JsonSerializer.Serialize(settings, NarratorJsonContext.Default.SpeechConfiguration));
    }

    public string GetDictionaryPath(SpeechConfiguration settings) =>
        Path.Combine(DirectoryPath, settings.ImportedDictionaryFileName);

    public ImportedDictionary LoadDictionary(SpeechConfiguration settings)
    {
        try
        {
            return new ImportedDictionary(ParseDictionary(File.ReadAllText(GetDictionaryPath(settings))));
        }
        catch (FileNotFoundException)
        {
            return new ImportedDictionary([], "A szótárfájl hiányzik. Importálhatsz egy JSON-fájlt.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return new ImportedDictionary([], $"A szótár betöltése sikertelen. {ex.Message}");
        }
    }

    public ImportedDictionary ImportDictionary(SpeechConfiguration settings, string sourcePath)
    {
        var json = File.ReadAllText(sourcePath);
        var entries = ParseDictionary(json);
        WriteAtomically(GetDictionaryPath(settings), json);
        return new ImportedDictionary(entries);
    }

    private static ImportedDictionaryEntry[] ParseDictionary(string json)
    {
        var entries = JsonSerializer.Deserialize(json, NarratorJsonContext.Default.ImportedDictionaryEntryArray)
            ?? throw new JsonException("A szótárnak JSON-tömböt kell tartalmaznia.");

        return entries
            .Where(item => item is not null &&
                !string.IsNullOrWhiteSpace(item.Term) && !string.IsNullOrWhiteSpace(item.LanguagePrefix))
            .Select(item => item with
            {
                Term = item.Term.Trim(),
                LanguagePrefix = item.LanguagePrefix.Trim(),
                Category = item.Category?.Trim()
            })
            .DistinctBy(item => item.Term, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(item => item.Term.Length)
            .ThenBy(item => item.Term, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    private static SpeechConfiguration Normalize(SpeechConfiguration settings)
    {
        var name = Path.GetFileName(settings.ImportedDictionaryFileName?.Trim()) ?? "";
        if (!name.EndsWith(".json", StringComparison.OrdinalIgnoreCase) || name.Length == ".json".Length ||
            name.Contains(':') || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            name.Equals(ConfigurationName, StringComparison.OrdinalIgnoreCase))
        {
            name = SpeechConfiguration.DefaultDictionaryFileName;
        }

        return settings with
        {
            Rate = Math.Clamp(settings.Rate, -10, 10),
            Volume = Math.Clamp(settings.Volume, 0, 100),
            ClipboardReadDelayMilliseconds = Math.Clamp(settings.ClipboardReadDelayMilliseconds, 0, 1000),
            ClipboardReadRetryCount = Math.Clamp(settings.ClipboardReadRetryCount, 1, 50),
            ClipboardReadRetryDelayMilliseconds = Math.Clamp(settings.ClipboardReadRetryDelayMilliseconds, 10, 1000),
            ImportedDictionaryFileName = name,
            ExplicitOverrides = settings.ExplicitOverrides
                .Where(item => item is not null &&
                    !string.IsNullOrWhiteSpace(item.Term) && !string.IsNullOrWhiteSpace(item.VoiceName))
                .ToArray()
        };
    }

    private static void WriteAtomically(string path, string content)
    {
        var temporaryPath = Path.Combine(Path.GetDirectoryName(path)!, $"{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllText(temporaryPath, content);
            File.Move(temporaryPath, path, overwrite: true);
        }
        finally
        {
            File.Delete(temporaryPath);
        }
    }
}
