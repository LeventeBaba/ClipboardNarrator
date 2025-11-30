using System.Speech.Synthesis;
using System.Text;
using System.Text.RegularExpressions;
using TextCopy;

namespace ClipboardNarrator;

internal class Program
{
    private static SpeechConfiguration configuration = new SpeechConfiguration();
    private static SpeechEngine? speechEngine;
    private static CancellationTokenSource? clipboardCts;
    private static Task? clipboardTask;
    private static bool clipboardMonitoringEnabled;

    private static void Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        configuration.Rate = 0;
        configuration.Volume = 100;

        speechEngine = new SpeechEngine(configuration);

        Console.WriteLine("Vágólap felolvasó (Windows narrátor / TTS)");
        Console.WriteLine();

        ConfigureVoice(speechEngine, configuration);

        bool exit = false;
        while (!exit)
        {
            Console.WriteLine();
            Console.WriteLine("Menü:");
            Console.WriteLine("1 - Nyelv és hang kiválasztása");
            Console.WriteLine("2 - Beszéd sebessége");
            Console.WriteLine("3 - Hangerő");
            Console.WriteLine("4 - Vágólap figyelés BE/KI");
            Console.WriteLine("5 - Aktuális beállítások");
            Console.WriteLine("6 - Teszt felolvasás");
            Console.WriteLine("0 - Kilépés");
            Console.Write("Választás: ");
            var choice = Console.ReadLine();

            switch (choice)
            {
                case "1":
                    ConfigureVoice(speechEngine, configuration);
                    break;
                case "2":
                    ConfigureRate(speechEngine, configuration);
                    break;
                case "3":
                    ConfigureVolume(speechEngine, configuration);
                    break;
                case "4":
                    ToggleClipboardMonitoring();
                    break;
                case "5":
                    PrintCurrentSettings();
                    break;
                case "6":
                    TestSpeak();
                    break;
                case "0":
                    exit = true;
                    break;
                default:
                    Console.WriteLine("Ismeretlen menüpont.");
                    break;
            }
        }

        StopClipboardMonitoring();
        speechEngine?.Stop();
        speechEngine?.Dispose();
    }

    private static void ConfigureVoice(SpeechEngine engine, SpeechConfiguration config)
    {
        var voices = engine.GetInstalledVoices().ToList();
        if (voices.Count == 0)
        {
            Console.WriteLine("Nem található telepített hang.");
            return;
        }

        var cultures = voices
            .Select(v => v.VoiceInfo.Culture)
            .DistinctBy(c => c.Name)
            .OrderBy(c => c.DisplayName)
            .ToList();

        Console.WriteLine();
        Console.WriteLine("Elérhető nyelvek:");
        for (int i = 0; i < cultures.Count; i++)
        {
            var c = cultures[i];
            Console.WriteLine($"{i + 1} - {c.DisplayName} ({c.Name})");
        }

        int languageIndex = ReadInt("Válassz nyelvet: ", 1, cultures.Count);
        var selectedCulture = cultures[languageIndex - 1];

        var voicesByCulture = voices
            .Where(v => v.VoiceInfo.Culture.Name == selectedCulture.Name)
            .ToList();

        var maleVoices = voicesByCulture
            .Where(v => v.VoiceInfo.Gender == VoiceGender.Male)
            .ToList();

        var femaleVoices = voicesByCulture
            .Where(v => v.VoiceInfo.Gender == VoiceGender.Female)
            .ToList();

        List<InstalledVoice> candidateVoices;

        if (maleVoices.Any() && femaleVoices.Any())
        {
            Console.WriteLine();
            Console.WriteLine("Válassz hangnemet:");
            Console.WriteLine("1 - Férfi hang");
            Console.WriteLine("2 - Női hang");
            int genderChoice = ReadInt("Választás: ", 1, 2);
            candidateVoices = genderChoice == 1 ? maleVoices : femaleVoices;
        }
        else if (maleVoices.Any())
        {
            Console.WriteLine("Csak férfi hang érhető el ezen a nyelven, azt használjuk.");
            candidateVoices = maleVoices;
        }
        else if (femaleVoices.Any())
        {
            Console.WriteLine("Csak női hang érhető el ezen a nyelven, azt használjuk.");
            candidateVoices = femaleVoices;
        }
        else
        {
            Console.WriteLine("Nincs kifejezetten férfi/női besorolású hang, az összes közül választhatsz.");
            candidateVoices = voicesByCulture;
        }

        if (candidateVoices.Count > 1)
        {
            Console.WriteLine();
            Console.WriteLine("Elérhető hangok a választott nyelven:");
            for (int i = 0; i < candidateVoices.Count; i++)
            {
                var info = candidateVoices[i].VoiceInfo;
                string gender = info.Gender switch
                {
                    VoiceGender.Male => "Férfi",
                    VoiceGender.Female => "Női",
                    VoiceGender.Neutral => "Semleges",
                    _ => "Ismeretlen"
                };
                Console.WriteLine($"{i + 1} - {info.Name} [{gender}]");
            }

            int voiceIndex = ReadInt("Válassz hangot: ", 1, candidateVoices.Count);
            var selectedVoice = candidateVoices[voiceIndex - 1];
            config.VoiceName = selectedVoice.VoiceInfo.Name;
        }
        else
        {
            var selectedVoice = candidateVoices[0];
            config.VoiceName = selectedVoice.VoiceInfo.Name;
            Console.WriteLine($"Automatikusan kiválasztott hang: {selectedVoice.VoiceInfo.Name}");
        }

        engine.ApplyConfiguration();

        Console.WriteLine("Hang beállítva.");
    }

    private static void ConfigureRate(SpeechEngine engine, SpeechConfiguration config)
    {
        Console.WriteLine();
        Console.WriteLine("Beszéd sebessége (-10 .. 10, 0 = normál):");
        int rate = ReadInt("Új érték: ", -10, 10);
        config.Rate = rate;
        engine.ApplyConfiguration();
        Console.WriteLine("Sebesség frissítve.");
    }

    private static void ConfigureVolume(SpeechEngine engine, SpeechConfiguration config)
    {
        Console.WriteLine();
        Console.WriteLine("Hangerő (0 .. 100):");
        int volume = ReadInt("Új érték: ", 0, 100);
        config.Volume = volume;
        engine.ApplyConfiguration();
        Console.WriteLine("Hangerő frissítve.");
    }

    private static void ToggleClipboardMonitoring()
    {
        if (!clipboardMonitoringEnabled)
        {
            StartClipboardMonitoring();
        }
        else
        {
            StopClipboardMonitoring();
        }
    }

    private static void StartClipboardMonitoring()
    {
        if (speechEngine == null)
        {
            Console.WriteLine("Hiba: nincs beszédmotor inicializálva.");
            return;
        }

        if (clipboardMonitoringEnabled)
        {
            Console.WriteLine("A vágólap figyelés már be van kapcsolva.");
            return;
        }

        clipboardCts = new CancellationTokenSource();
        var token = clipboardCts.Token;
        clipboardTask = Task.Run(() => WatchClipboardAsync(speechEngine, token));
        clipboardMonitoringEnabled = true;
        Console.WriteLine("Vágólap figyelés bekapcsolva. Minden újonnan kimásolt szöveg felolvasásra kerül.");
    }

    private static void StopClipboardMonitoring()
    {
        if (!clipboardMonitoringEnabled)
        {
            return;
        }

        try
        {
            clipboardCts?.Cancel();
        }
        catch
        {
        }

        speechEngine?.Stop();
        clipboardMonitoringEnabled = false;
        Console.WriteLine("Vágólap figyelés kikapcsolva, felolvasás leállítva.");
    }

    private static void PrintCurrentSettings()
    {
        Console.WriteLine();
        Console.WriteLine("Aktuális beállítások:");
        Console.WriteLine($"Hang neve: {configuration.VoiceName ?? "alapértelmezett"}");
        Console.WriteLine($"Sebesség: {configuration.Rate}");
        Console.WriteLine($"Hangerő: {configuration.Volume}");
        Console.WriteLine($"Vágólap figyelés: {(clipboardMonitoringEnabled ? "BE" : "KI")}");
    }

    private static void TestSpeak()
    {
        if (speechEngine == null)
        {
            Console.WriteLine("Hiba: nincs beszédmotor inicializálva.");
            return;
        }

        Console.Write("Teszt szöveg (Enter = alapértelmezett): ");
        var text = Console.ReadLine();
        if (string.IsNullOrWhiteSpace(text))
        {
            text = "Ez egy teszt felolvasás.";
        }

        var processed = TextPreprocessor.Preprocess(text);
        speechEngine.Speak(processed);
    }

    private static int ReadInt(string prompt, int min, int max)
    {
        while (true)
        {
            Console.Write(prompt);
            var input = Console.ReadLine();
            if (int.TryParse(input, out int value) && value >= min && value <= max)
            {
                return value;
            }

            Console.WriteLine($"Adj meg egy számot {min} és {max} között.");
        }
    }

    private static async Task WatchClipboardAsync(SpeechEngine engine, CancellationToken token)
    {
        string lastText = string.Empty;

        while (!token.IsCancellationRequested)
        {
            try
            {
                var raw = ClipboardService.GetText();
                if (!string.IsNullOrWhiteSpace(raw))
                {
                    var processed = TextPreprocessor.Preprocess(raw);
                    if (!string.IsNullOrEmpty(processed) &&
                        !string.Equals(processed, lastText, StringComparison.Ordinal))
                    {
                        lastText = processed;
                        engine.Speak(processed);
                    }
                }
            }
            catch
            {
            }

            try
            {
                await Task.Delay(300, token);
            }
            catch (TaskCanceledException)
            {
                break;
            }
        }
    }
}

internal class SpeechConfiguration
{
    public string? VoiceName { get; set; }
    public int Rate { get; set; }
    public int Volume { get; set; }
}

internal sealed class SpeechEngine : IDisposable
{
    private readonly SpeechSynthesizer synthesizer;
    private readonly object syncRoot = new object();
    private readonly SpeechConfiguration configuration;

    public SpeechEngine(SpeechConfiguration configuration)
    {
        this.configuration = configuration;
        synthesizer = new SpeechSynthesizer();
        synthesizer.SetOutputToDefaultAudioDevice();
    }

    public IReadOnlyList<InstalledVoice> GetInstalledVoices()
    {
        lock (syncRoot)
        {
            return synthesizer.GetInstalledVoices().ToList();
        }
    }

    public void ApplyConfiguration()
    {
        lock (syncRoot)
        {
            synthesizer.SpeakAsyncCancelAll();

            if (!string.IsNullOrWhiteSpace(configuration.VoiceName))
            {
                synthesizer.SelectVoice(configuration.VoiceName);
            }

            synthesizer.Rate = configuration.Rate;
            synthesizer.Volume = configuration.Volume;
        }
    }

    public void Speak(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        lock (syncRoot)
        {
            synthesizer.SpeakAsyncCancelAll();

            if (!string.IsNullOrWhiteSpace(configuration.VoiceName))
            {
                synthesizer.SelectVoice(configuration.VoiceName);
            }

            synthesizer.Rate = configuration.Rate;
            synthesizer.Volume = configuration.Volume;
            synthesizer.SpeakAsync(text);
        }
    }

    public void Stop()
    {
        lock (syncRoot)
        {
            synthesizer.SpeakAsyncCancelAll();
        }
    }

    public void Dispose()
    {
        lock (syncRoot)
        {
            synthesizer.Dispose();
        }
    }
}

internal static class TextPreprocessor
{
    private static readonly Regex HyphenNewlineRegex =
        new Regex(@"(\w)-\s*[\r\n]+(\w)", RegexOptions.Compiled);

    private static readonly Regex WhitespaceRegex =
        new Regex(@"\s+", RegexOptions.Compiled);

    public static string Preprocess(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return string.Empty;
        }

        var text = input.Replace("\r\n", "\n").Replace("\r", "\n");
        text = HyphenNewlineRegex.Replace(text, "$1$2");
        text = text.Replace("\n", " ");
        text = WhitespaceRegex.Replace(text, " ");
        return text.Trim();
    }
}