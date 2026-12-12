using System.Globalization;
using System.Text;
using ClipboardNarrator;

internal static class Program
{
    [STAThread]
    private static int Main()
    {
        Console.InputEncoding = Encoding.UTF8;
        Console.OutputEncoding = Encoding.UTF8;

        try
        {
            using var instance = NarratorInstance.TryAcquire();
            if (instance is null)
            {
                Console.Error.WriteLine("A ClipboardNarrator már fut. A nyitott ablakban kezelheted.");
                return 1;
            }

            using var narrator = new NarratorSession();
            narrator.ErrorOccurred += Console.Error.WriteLine;
            Console.WriteLine("ClipboardNarrator – Vágólap-felolvasó");
            if (narrator.Voices.Count == 0)
            {
                Console.Error.WriteLine("A Windowsban telepíts legalább egy asztali felolvasóhangot, majd indítsd újra az alkalmazást.");
                return 1;
            }

            if (narrator.RequiresSetup)
            {
                RunSetup(narrator);
            }
            else
            {
                narrator.Start();
            }

            Console.WriteLine($"Vágólap-felolvasás: {OnOff(narrator.Settings.ClipboardReadingEnabled)}");
            Console.WriteLine(narrator.DictionaryStatus);
            RunMenu(narrator);
            return 0;
        }
        catch (EndOfStreamException)
        {
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Hiba. {ex.Message}");
            return 1;
        }
    }

    private static void RunSetup(NarratorSession narrator)
    {
        var current = narrator.Settings;
        Console.WriteLine();
        Console.WriteLine("1/3 – Felolvasás nyelve és hangja");
        var voice = SelectVoice(narrator.Voices, current.BaseVoiceName);
        Console.WriteLine("2/3 – Sebesség és hangerő");
        int rate = ReadInt("Sebesség (-10 és 10 között)", -10, 10, current.Rate);
        int volume = ReadInt("Hangerő (0 és 100 között)", 0, 100, current.Volume);
        Console.WriteLine("3/3 – A vágólap és a szöveg feldolgozása");
        bool enabled = ReadBool("Vágólap-felolvasás indításkor", current.ClipboardReadingEnabled);
        bool autoLanguage = ReadBool("Automatikus nyelvváltás", current.AutoLanguageSwitchingEnabled);
        bool cleanup = ReadBool("Textractor/KiriKiri metaadat-szűrés", current.TextractorMetadataCleanupEnabled);
        var updated = current with
        {
            BaseVoiceName = voice.Name,
            Rate = rate,
            Volume = volume,
            ClipboardReadingEnabled = enabled,
            AutoLanguageSwitchingEnabled = autoLanguage,
            TextractorMetadataCleanupEnabled = cleanup
        };
        if (ReadBool("Beállítod a vágólap olvasási késleltetését és újrapróbálkozásait?", false))
        {
            updated = ReadAdvancedSettings(updated);
        }

        narrator.SaveSettings(updated);
        Console.WriteLine("Beállítások mentve.");
    }

    private static void RunMenu(NarratorSession narrator)
    {
        while (true)
        {
            Console.WriteLine("""

                1 – Felolvasás nyelve és hangja
                2 – Beszédsebesség
                3 – Hangerő
                4 – Vágólap-felolvasás be- vagy kikapcsolása
                5 – Mentett beállítások
                6 – Próba felolvasása
                7 – Automatikus nyelvváltás be- vagy kikapcsolása
                8 – Egyéni kiejtési szabályok
                9 – Romaji szótár importálása vagy újratöltése
                10 – Textractor/KiriKiri metaadat-szűrés be- vagy kikapcsolása
                11 – Vágólap olvasási késleltetése és újrapróbálkozásai
                12 – Felolvasás leállítása
                0 – Kilépés
                """);
            var current = narrator.Settings;
            try
            {
                switch (ReadLine("Választás"))
                {
                    case "0":
                        return;
                    case "1":
                        narrator.SaveSettings(current with
                        {
                            BaseVoiceName = SelectVoice(narrator.Voices, current.BaseVoiceName).Name
                        });
                        break;
                    case "2":
                        narrator.SaveSettings(current with
                        {
                            Rate = ReadInt("Sebesség", -10, 10, current.Rate)
                        });
                        break;
                    case "3":
                        narrator.SaveSettings(current with
                        {
                            Volume = ReadInt("Hangerő", 0, 100, current.Volume)
                        });
                        break;
                    case "4":
                        narrator.SaveSettings(current with { ClipboardReadingEnabled = !current.ClipboardReadingEnabled });
                        Console.WriteLine($"Vágólap-felolvasás: {OnOff(narrator.Settings.ClipboardReadingEnabled)}");
                        break;
                    case "5":
                        PrintSettings(narrator);
                        break;
                    case "6":
                        var text = ReadLine("Teszt szöveg (Enter = alapértelmezett)");
                        narrator.ReadTest(string.IsNullOrWhiteSpace(text)
                            ? "Makoto met Kotori and Iyo. onii-chan said itadakimasu. ことり と 伊予。"
                            : text);
                        break;
                    case "7":
                        narrator.SaveSettings(current with { AutoLanguageSwitchingEnabled = !current.AutoLanguageSwitchingEnabled });
                        Console.WriteLine($"Automatikus nyelvváltás: {OnOff(narrator.Settings.AutoLanguageSwitchingEnabled)}");
                        break;
                    case "8":
                        ManageOverrides(narrator);
                        break;
                    case "9":
                        ManageDictionary(narrator);
                        break;
                    case "10":
                        narrator.SaveSettings(current with { TextractorMetadataCleanupEnabled = !current.TextractorMetadataCleanupEnabled });
                        Console.WriteLine($"Textractor/KiriKiri metaadat-szűrés: {OnOff(narrator.Settings.TextractorMetadataCleanupEnabled)}");
                        break;
                    case "11":
                        narrator.SaveSettings(ReadAdvancedSettings(current));
                        break;
                    case "12":
                        narrator.StopSpeaking();
                        break;
                    default:
                        Console.WriteLine("Ismeretlen menüpont.");
                        break;
                }
            }
            catch (Exception ex) when (ex is not EndOfStreamException)
            {
                Console.Error.WriteLine($"Hiba. {ex.Message}");
            }
        }
    }

    private static SpeechConfiguration ReadAdvancedSettings(SpeechConfiguration current) => current with
    {
        ClipboardReadDelayMilliseconds = ReadInt("Késleltetés (ms)", 0, 1000, current.ClipboardReadDelayMilliseconds),
        ClipboardReadRetryCount = ReadInt("Próbálkozások száma", 1, 50, current.ClipboardReadRetryCount),
        ClipboardReadRetryDelayMilliseconds = ReadInt("Próbálkozások közti idő (ms)", 10, 1000,
            current.ClipboardReadRetryDelayMilliseconds)
    };

    private static void PrintSettings(NarratorSession narrator)
    {
        var settings = narrator.Settings;
        var voice = narrator.Voices.FirstOrDefault(item => item.Name.Equals(settings.BaseVoiceName,
            StringComparison.OrdinalIgnoreCase));
        Console.WriteLine($"""
            Nyelv: {voice?.Culture.DisplayName}
            Hang: {settings.BaseVoiceName}
            Sebesség: {settings.Rate}
            Hangerő: {settings.Volume}
            Vágólap-felolvasás: {OnOff(settings.ClipboardReadingEnabled)}
            Automatikus nyelvváltás: {OnOff(settings.AutoLanguageSwitchingEnabled)}
            Textractor/KiriKiri metaadat-szűrés: {OnOff(settings.TextractorMetadataCleanupEnabled)}
            Késleltetés: {settings.ClipboardReadDelayMilliseconds} ms
            Próbálkozások: {settings.ClipboardReadRetryCount}, {settings.ClipboardReadRetryDelayMilliseconds} ms időközzel
            Egyéni szabályok: {settings.ExplicitOverrides.Length}
            Szótár: {narrator.DictionaryPath}
            {narrator.DictionaryStatus}
            Adatmappa: {NarratorSession.DataDirectory}
            """);
    }

    private static void ManageOverrides(NarratorSession narrator)
    {
        while (true)
        {
            var entries = narrator.Settings.ExplicitOverrides;
            Console.WriteLine();
            if (entries.Length == 0)
            {
                Console.WriteLine("Nincs egyéni kiejtési szabály.");
            }

            for (int i = 0; i < entries.Length; i++)
            {
                Console.WriteLine($"{i + 1} – {entries[i].Term} → {entries[i].VoiceName}");
            }

            Console.WriteLine("1 – Hozzáadás   2 – Szerkesztés   3 – Törlés   0 – Vissza");
            var choice = ReadLine("Választás");
            switch (choice)
            {
                case "0":
                    return;
                case "1":
                    EditOverride(narrator, null);
                    break;
                case "2" when entries.Length > 0:
                    EditOverride(narrator, entries[ReadInt("Szabály sorszáma", 1, entries.Length) - 1]);
                    break;
                case "3" when entries.Length > 0:
                    var entry = entries[ReadInt("Szabály sorszáma", 1, entries.Length) - 1];
                    if (ReadBool($"Törlöd ezt a szabályt? {entry.Term}", false))
                    {
                        narrator.RemoveOverride(entry);
                    }
                    break;
                default:
                    Console.WriteLine("Ez a művelet most nem választható.");
                    break;
            }
        }
    }

    private static void EditOverride(NarratorSession narrator, PhraseVoiceOverride? previous)
    {
        var term = ReadLine(previous is null ? "Szó vagy kifejezés" : $"Szó vagy kifejezés [{previous.Term}]");
        if (term.Length == 0)
        {
            if (previous is null)
            {
                return;
            }

            term = previous.Term;
        }

        var voice = SelectVoice(narrator.Voices, previous?.VoiceName ?? narrator.Settings.BaseVoiceName);
        var ignoreCase = ReadBool("Kis- és nagybetűk figyelmen kívül hagyása", previous?.IgnoreCase ?? true);
        var wholeWord = ReadBool("Csak teljes szó vagy kifejezés egyezésekor", previous?.MatchWholeWord ?? true);
        narrator.SaveOverride(new PhraseVoiceOverride(term, voice.Name, ignoreCase, wholeWord), previous);
    }

    private static void ManageDictionary(NarratorSession narrator)
    {
        Console.WriteLine(narrator.DictionaryPath);
        var source = ReadLine("Importálandó JSON elérési útja (Enter = a helyi szótár újratöltése)").Trim('"');
        if (source.Length == 0)
        {
            narrator.ReloadDictionary();
        }
        else if (ReadBool("A kiválasztott JSON-ra cseréled az importált szótárat?", false))
        {
            narrator.ImportDictionary(source);
        }

        Console.WriteLine(narrator.DictionaryStatus);
    }

    private static SpeechVoice SelectVoice(IReadOnlyList<SpeechVoice> voices, string? defaultName)
    {
        var current = voices.FirstOrDefault(voice => voice.Name.Equals(defaultName, StringComparison.OrdinalIgnoreCase))
            ?? voices.FirstOrDefault(voice => voice.Culture.Name.Equals(CultureInfo.CurrentUICulture.Name,
                StringComparison.OrdinalIgnoreCase))
            ?? voices[0];
        var languages = voices.Select(voice => voice.Culture).DistinctBy(culture => culture.Name).ToArray();
        for (int i = 0; i < languages.Length; i++)
        {
            Console.WriteLine($"{i + 1} – {languages[i].DisplayName} ({languages[i].Name})");
        }

        int languageIndex = ReadInt("Nyelv sorszáma", 1, languages.Length,
            Array.FindIndex(languages, language => language.Name == current.Culture.Name) + 1);
        var available = voices.Where(voice => voice.Culture.Name == languages[languageIndex - 1].Name).ToArray();
        if (available.Length == 1)
        {
            Console.WriteLine($"Hang: {available[0].Name}");
            return available[0];
        }

        for (int i = 0; i < available.Length; i++)
        {
            Console.WriteLine($"{i + 1} – {available[i].Name}");
        }

        int defaultIndex = Array.IndexOf(available, current);
        return available[ReadInt("Hang sorszáma", 1, available.Length, Math.Max(0, defaultIndex) + 1) - 1];
    }

    private static string OnOff(bool value) => value ? "be" : "ki";

    private static string ReadLine(string prompt)
    {
        Console.Write($"{prompt}: ");
        return Console.ReadLine()?.Trim() ?? throw new EndOfStreamException();
    }

    private static int ReadInt(string prompt, int minimum, int maximum, int? defaultValue = null)
    {
        while (true)
        {
            var input = ReadLine(defaultValue is { } value ? $"{prompt} [{value}]" : prompt);
            if (input.Length == 0 && defaultValue is int fallback)
            {
                return fallback;
            }

            if (int.TryParse(input, out int result) && result >= minimum && result <= maximum)
            {
                return result;
            }

            Console.WriteLine($"Adj meg egy számot {minimum} és {maximum} között.");
        }
    }

    private static bool ReadBool(string prompt, bool defaultValue)
    {
        while (true)
        {
            switch (ReadLine($"{prompt} (i/n) [{(defaultValue ? "i" : "n")}]").ToLowerInvariant())
            {
                case "":
                    return defaultValue;
                case "i":
                case "igen":
                    return true;
                case "n":
                case "nem":
                    return false;
                default:
                    Console.WriteLine("Az i az igen, az n a nem.");
                    break;
            }
        }
    }
}
