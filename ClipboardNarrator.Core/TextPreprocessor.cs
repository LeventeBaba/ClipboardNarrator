using System.Text.RegularExpressions;

namespace ClipboardNarrator;

internal static class TextPreprocessor
{
    private static readonly Regex TextractorSpeakerRegex =
        new(@"\\center:([^\\\r\n]+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex TextractorKnownCommandRegex =
        new(@"\\(?:h|s|v):|\\(?:f|c);[^:\\\r\n]*:", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex TextractorPartialKnownCommandRegex =
        new(@"\\(?:h|s|v)\b:?|\\(?:f|c)(?:;[^\s\\:\r\n]*)?:?", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Regex TextractorGenericCommandRegex =
        new(@"\\[A-Za-z][A-Za-z0-9_]*(?:;[^:\\\r\n]*)?:", RegexOptions.Compiled);

    private static readonly Regex RepeatedSpeakerPrefixRegex =
        new(@"^\s*([^:\r\n]{1,40}:\s+)(?:\1)+", RegexOptions.Compiled);

    private static readonly Regex HyphenNewlineRegex =
        new(@"(\w)-\s*[\r\n]+(\w)", RegexOptions.Compiled);

    private static readonly Regex WhitespaceRegex =
        new(@"\s+", RegexOptions.Compiled);

    public static string Preprocess(string input, bool textractorMetadataCleanupEnabled)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return string.Empty;
        }

        var text = input.Replace("\r\n", "\n").Replace("\r", "\n");

        if (textractorMetadataCleanupEnabled)
        {
            text = CleanupTextractorMetadata(text);
        }

        text = HyphenNewlineRegex.Replace(text, "$1$2");
        text = text.Replace("\n", " ");
        text = WhitespaceRegex.Replace(text, " ");
        return text.Trim();
    }

    private static string CleanupTextractorMetadata(string text)
    {
        text = TextractorSpeakerRegex.Replace(text, match =>
        {
            var speaker = CleanupSpeakerName(match.Groups[1].Value);
            return string.IsNullOrWhiteSpace(speaker) ? " " : $"{speaker}: ";
        });

        text = TextractorKnownCommandRegex.Replace(text, " ");
        text = TextractorGenericCommandRegex.Replace(text, " ");
        text = TextractorPartialKnownCommandRegex.Replace(text, " ");

        text = text.Replace("「", string.Empty).Replace("」", string.Empty);
        text = text.Replace("『", string.Empty).Replace("』", string.Empty);

        return RepeatedSpeakerPrefixRegex.Replace(text, "$1");
    }

    private static string CleanupSpeakerName(string speaker)
    {
        speaker = speaker.Replace("「", string.Empty).Replace("」", string.Empty);
        speaker = speaker.Replace("『", string.Empty).Replace("』", string.Empty);
        return WhitespaceRegex.Replace(speaker, " ").Trim();
    }
}
