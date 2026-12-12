using System.Globalization;
using System.Text.Json.Serialization;

namespace ClipboardNarrator;

public sealed record SpeechConfiguration(
    bool SetupCompleted = false,
    string? BaseVoiceName = null,
    int Rate = 0,
    int Volume = 100,
    bool ClipboardReadingEnabled = true,
    bool AutoLanguageSwitchingEnabled = true,
    bool TextractorMetadataCleanupEnabled = false,
    int ClipboardReadDelayMilliseconds = 30,
    int ClipboardReadRetryCount = 10,
    int ClipboardReadRetryDelayMilliseconds = 50,
    string ImportedDictionaryFileName = SpeechConfiguration.DefaultDictionaryFileName,
    PhraseVoiceOverride[]? ExplicitOverrides = null)
{
    public const string DefaultDictionaryFileName = "japanese-romaji-dictionary.json";

    public PhraseVoiceOverride[] ExplicitOverrides { get; init; } = ExplicitOverrides ?? [];
}

public sealed record PhraseVoiceOverride(
    string Term, string VoiceName, bool IgnoreCase = true, bool MatchWholeWord = true);

public sealed record SpeechVoice(string Name, CultureInfo Culture);

internal sealed record ImportedDictionaryEntry(
    string Term = "",
    string LanguagePrefix = "ja",
    bool IgnoreCase = true,
    bool MatchWholeWord = true,
    string? Category = null);

internal sealed record ImportedDictionary(ImportedDictionaryEntry[] Entries, string? Error = null);

[JsonSourceGenerationOptions(WriteIndented = true, PropertyNameCaseInsensitive = true,
    ReadCommentHandling = System.Text.Json.JsonCommentHandling.Skip, AllowTrailingCommas = true)]
[JsonSerializable(typeof(SpeechConfiguration))]
[JsonSerializable(typeof(ImportedDictionaryEntry[]))]
internal sealed partial class NarratorJsonContext : JsonSerializerContext;
