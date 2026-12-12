using System.Globalization;
using ClipboardNarrator;

namespace ClipboardNarrator.Desktop;

internal sealed class VoicePicker
{
    private readonly IReadOnlyList<SpeechVoice> voices;

    public VoicePicker(IReadOnlyList<SpeechVoice> voices, string? selectedVoice)
    {
        this.voices = voices;
        Languages = CreateCombo("A felolvasás nyelve");
        Voices = CreateCombo("Felolvasóhang");

        var current = voices.FirstOrDefault(voice =>
                voice.Name.Equals(selectedVoice, StringComparison.OrdinalIgnoreCase))
            ?? voices.FirstOrDefault(voice => voice.Culture.Name.Equals(CultureInfo.CurrentUICulture.Name,
                StringComparison.OrdinalIgnoreCase))
            ?? voices[0];

        foreach (var culture in voices.Select(voice => voice.Culture).DistinctBy(culture => culture.Name))
        {
            var choice = new LanguageChoice(culture);
            int index = Languages.Items.Add(choice);
            if (culture.Name == current.Culture.Name)
            {
                Languages.SelectedIndex = index;
            }
        }

        UpdateVoices(current.Name);
        Languages.SelectedIndexChanged += (_, _) => UpdateVoices(null);
    }

    public ComboBox Languages { get; }
    public ComboBox Voices { get; }
    public SpeechVoice SelectedVoice => ((VoiceChoice)Voices.SelectedItem!).Voice;

    private void UpdateVoices(string? preferredVoice)
    {
        if (Languages.SelectedItem is not LanguageChoice language)
        {
            return;
        }

        Voices.Items.Clear();
        foreach (var voice in voices.Where(voice => voice.Culture.Name == language.Culture.Name))
        {
            var choice = new VoiceChoice(voice);
            int index = Voices.Items.Add(choice);
            if (voice.Name == preferredVoice)
            {
                Voices.SelectedIndex = index;
            }
        }

        if (Voices.SelectedIndex < 0)
        {
            Voices.SelectedIndex = 0;
        }
    }

    private static ComboBox CreateCombo(string name) => new()
    {
        AccessibleName = name,
        DropDownStyle = ComboBoxStyle.DropDownList,
        Dock = DockStyle.Top,
        IntegralHeight = true
    };

    private sealed record LanguageChoice(CultureInfo Culture)
    {
        public override string ToString() => $"{Culture.DisplayName} ({Culture.Name})";
    }

    private sealed record VoiceChoice(SpeechVoice Voice)
    {
        public override string ToString() => Voice.Name;
    }
}
