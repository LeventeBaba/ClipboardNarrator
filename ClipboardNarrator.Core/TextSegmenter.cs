namespace ClipboardNarrator;

internal static class TextSegmenter
{
    public static List<SpeechSegment> BuildSegments(
        string input,
        SpeechConfiguration configuration,
        IReadOnlyList<SpeechVoice> installedVoices,
        IReadOnlyList<ImportedDictionaryEntry> importedEntries)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return new List<SpeechSegment>();
        }

        var voiceLookup = installedVoices
            .Select(v => v.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        string? baseVoice = configuration.BaseVoiceName;
        var ranges = FindOverrideRanges(input, configuration.ExplicitOverrides, importedEntries, voiceLookup, installedVoices);

        var result = new List<SpeechSegment>();
        int position = 0;

        foreach (var range in ranges)
        {
            if (range.Start > position)
            {
                var plainPart = input[position..range.Start];
                result.AddRange(SplitByDetectedScript(plainPart, baseVoice, configuration.AutoLanguageSwitchingEnabled, installedVoices));
            }

            var overrideText = input[range.Start..range.End];
            result.Add(new SpeechSegment(overrideText, range.VoiceName));
            position = range.End;
        }

        if (position < input.Length)
        {
            var tail = input[position..];
            result.AddRange(SplitByDetectedScript(tail, baseVoice, configuration.AutoLanguageSwitchingEnabled, installedVoices));
        }

        return MergeAdjacent(result, baseVoice);
    }

    private static List<OverrideRange> FindOverrideRanges(
        string input,
        IEnumerable<PhraseVoiceOverride> explicitOverrides,
        IReadOnlyList<ImportedDictionaryEntry> importedEntries,
        HashSet<string> validVoiceNames,
        IReadOnlyList<SpeechVoice> installedVoices)
    {
        var allOverrides = new List<ResolvedOverride>();

        foreach (var item in explicitOverrides)
        {
            if (string.IsNullOrWhiteSpace(item.Term) || string.IsNullOrWhiteSpace(item.VoiceName) || !validVoiceNames.Contains(item.VoiceName))
            {
                continue;
            }

            allOverrides.Add(new ResolvedOverride(item.Term, item.VoiceName, item.IgnoreCase, item.MatchWholeWord, 100));
        }

        foreach (var item in importedEntries)
        {
            if (string.IsNullOrWhiteSpace(item.Term) || string.IsNullOrWhiteSpace(item.LanguagePrefix))
            {
                continue;
            }

            var resolvedVoice = ResolveVoiceByLanguagePrefix(item.LanguagePrefix, installedVoices);
            if (string.IsNullOrWhiteSpace(resolvedVoice))
            {
                continue;
            }

            allOverrides.Add(new ResolvedOverride(item.Term, resolvedVoice, item.IgnoreCase, item.MatchWholeWord, 10));
        }

        var orderedOverrides = allOverrides
            .OrderByDescending(x => x.Priority)
            .ThenByDescending(x => x.Term.Length)
            .ThenBy(x => x.Term, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (input.Length == 0)
        {
            return new List<OverrideRange>();
        }

        var occupied = new bool[input.Length];
        var ranges = new List<OverrideRange>();

        foreach (var item in orderedOverrides)
        {
            var comparison = item.IgnoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            int searchIndex = 0;

            while (searchIndex < input.Length)
            {
                int index = input.IndexOf(item.Term, searchIndex, comparison);
                if (index < 0)
                {
                    break;
                }

                int end = index + item.Term.Length;
                bool overlaps = false;
                for (int i = index; i < end; i++)
                {
                    if (occupied[i])
                    {
                        overlaps = true;
                        break;
                    }
                }

                bool boundaryOk = !item.MatchWholeWord || IsWholeWordMatch(input, index, end);

                if (!overlaps && boundaryOk)
                {
                    for (int i = index; i < end; i++)
                    {
                        occupied[i] = true;
                    }

                    ranges.Add(new OverrideRange(index, end, item.VoiceName));
                }

                searchIndex = index + 1;
            }
        }

        return ranges.OrderBy(x => x.Start).ToList();
    }

    private static bool IsWholeWordMatch(string input, int start, int end)
    {
        bool leftOk = start == 0 || !IsWordLike(input[start - 1]);
        bool rightOk = end >= input.Length || !IsWordLike(input[end]);
        return leftOk && rightOk;
    }

    private static bool IsWordLike(char c)
    {
        return char.IsLetterOrDigit(c) || c == '_' || c == '\'';
    }

    private static string? ResolveVoiceByLanguagePrefix(string languagePrefix, IReadOnlyList<SpeechVoice> installedVoices)
    {
        var matchingVoice = installedVoices
            .FirstOrDefault(v => v.Culture.Name.StartsWith(languagePrefix, StringComparison.OrdinalIgnoreCase));

        return matchingVoice?.Name;
    }

    private static IEnumerable<SpeechSegment> SplitByDetectedScript(
        string text,
        string? baseVoiceName,
        bool autoSwitchEnabled,
        IReadOnlyList<SpeechVoice> installedVoices)
    {
        if (string.IsNullOrEmpty(text))
        {
            yield break;
        }

        if (!autoSwitchEnabled)
        {
            yield return new SpeechSegment(text, baseVoiceName);
            yield break;
        }

        int start = 0;
        ScriptKind currentKind = DetectScriptKind(text[0]);

        for (int i = 1; i < text.Length; i++)
        {
            var nextKind = DetectScriptKind(text[i]);
            if (nextKind == currentKind)
            {
                continue;
            }

            var part = text[start..i];
            yield return new SpeechSegment(part, ResolveVoiceForScript(currentKind, baseVoiceName, installedVoices));
            start = i;
            currentKind = nextKind;
        }

        yield return new SpeechSegment(text[start..], ResolveVoiceForScript(currentKind, baseVoiceName, installedVoices));
    }

    private static string? ResolveVoiceForScript(
        ScriptKind scriptKind,
        string? baseVoiceName,
        IReadOnlyList<SpeechVoice> installedVoices)
    {
        string? preferredPrefix = scriptKind switch
        {
            ScriptKind.Japanese => "ja",
            ScriptKind.EastAsianHan => FindPreferredEastAsianVoicePrefix(installedVoices),
            ScriptKind.Chinese => "zh",
            ScriptKind.Korean => "ko",
            ScriptKind.Cyrillic => "ru",
            ScriptKind.Arabic => "ar",
            ScriptKind.Greek => "el",
            ScriptKind.Hebrew => "he",
            _ => null
        };

        if (preferredPrefix == null)
        {
            return baseVoiceName;
        }

        var matchingVoice = installedVoices
            .FirstOrDefault(v => v.Culture.Name.StartsWith(preferredPrefix, StringComparison.OrdinalIgnoreCase));

        return matchingVoice?.Name ?? baseVoiceName;
    }

    private static string? FindPreferredEastAsianVoicePrefix(IReadOnlyList<SpeechVoice> installedVoices)
    {
        bool hasJapanese = installedVoices.Any(v => v.Culture.Name.StartsWith("ja", StringComparison.OrdinalIgnoreCase));
        if (hasJapanese)
        {
            return "ja";
        }

        bool hasChinese = installedVoices.Any(v => v.Culture.Name.StartsWith("zh", StringComparison.OrdinalIgnoreCase));
        if (hasChinese)
        {
            return "zh";
        }

        return null;
    }

    private static ScriptKind DetectScriptKind(char c)
    {
        if (char.IsWhiteSpace(c) || char.IsPunctuation(c) || char.IsDigit(c) || char.IsSymbol(c))
        {
            return ScriptKind.Common;
        }

        int codePoint = c;

        if (IsInRange(codePoint, 0x3040, 0x309F) || IsInRange(codePoint, 0x30A0, 0x30FF) || IsInRange(codePoint, 0x31F0, 0x31FF))
        {
            return ScriptKind.Japanese;
        }

        if (IsInRange(codePoint, 0x4E00, 0x9FFF) || IsInRange(codePoint, 0x3400, 0x4DBF))
        {
            return ScriptKind.EastAsianHan;
        }

        if (IsInRange(codePoint, 0xAC00, 0xD7AF) || IsInRange(codePoint, 0x1100, 0x11FF))
        {
            return ScriptKind.Korean;
        }

        if (IsInRange(codePoint, 0x0400, 0x04FF) || IsInRange(codePoint, 0x0500, 0x052F))
        {
            return ScriptKind.Cyrillic;
        }

        if (IsInRange(codePoint, 0x0600, 0x06FF) || IsInRange(codePoint, 0x0750, 0x077F))
        {
            return ScriptKind.Arabic;
        }

        if (IsInRange(codePoint, 0x0370, 0x03FF))
        {
            return ScriptKind.Greek;
        }

        if (IsInRange(codePoint, 0x0590, 0x05FF))
        {
            return ScriptKind.Hebrew;
        }

        return ScriptKind.Common;
    }

    private static bool IsInRange(int value, int min, int max)
    {
        return value >= min && value <= max;
    }

    private static List<SpeechSegment> MergeAdjacent(List<SpeechSegment> segments, string? baseVoice)
    {
        var merged = new List<SpeechSegment>();

        foreach (var segment in segments)
        {
            if (string.IsNullOrEmpty(segment.Text))
            {
                continue;
            }

            if (merged.Count == 0)
            {
                merged.Add(segment);
                continue;
            }

            var last = merged[^1];
            if (string.Equals(last.VoiceName ?? baseVoice, segment.VoiceName ?? baseVoice, StringComparison.OrdinalIgnoreCase))
            {
                merged[^1] = new SpeechSegment(last.Text + segment.Text, last.VoiceName);
            }
            else
            {
                merged.Add(segment);
            }
        }

        return merged;
    }
}

internal readonly record struct SpeechSegment(string Text, string? VoiceName);
internal readonly record struct OverrideRange(int Start, int End, string VoiceName);
internal readonly record struct ResolvedOverride(string Term, string VoiceName, bool IgnoreCase, bool MatchWholeWord, int Priority);

internal enum ScriptKind
{
    Common,
    Japanese,
    EastAsianHan,
    Chinese,
    Korean,
    Cyrillic,
    Arabic,
    Greek,
    Hebrew
}
