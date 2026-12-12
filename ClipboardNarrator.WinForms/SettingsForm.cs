using ClipboardNarrator;

namespace ClipboardNarrator.Desktop;

internal sealed class SettingsForm : NarratorWindow
{
    private readonly NarratorSession narrator;
    private readonly VoicePicker picker;
    private readonly NumericUpDown rate;
    private readonly NumericUpDown volume;
    private readonly CheckBox readClipboard;
    private readonly CheckBox switchLanguage;
    private readonly CheckBox cleanTextractor;
    private readonly NumericUpDown readDelay;
    private readonly NumericUpDown retries;
    private readonly NumericUpDown retryDelay;
    private readonly TableLayoutPanel voicePage;
    private readonly TableLayoutPanel clipboardPage;
    private readonly Button next;
    private readonly Button back;
    private readonly Button save;
    private readonly bool firstRun;

    public SettingsForm(NarratorSession narrator, bool firstRun)
        : base(firstRun ? "ClipboardNarrator – Első beállítás" : "ClipboardNarrator – Beállítások")
    {
        this.narrator = narrator;
        this.firstRun = firstRun;
        var settings = narrator.Settings;
        picker = new VoicePicker(narrator.Voices, settings.BaseVoiceName);

        voicePage = CreateColumn();
        voicePage.Dock = DockStyle.Top;
        AddRow(voicePage, Caption(firstRun ? "1/2 – Nyelv és hang" : "Nyelv és hang", heading: true));
        AddField(voicePage, "&Nyelv", picker.Languages);
        AddField(voicePage, "&Hang", picker.Voices);
        rate = AddNumber(voicePage, "&Sebesség (-10…10, normál: 0)", "Beszédsebesség", -10, 10, settings.Rate);
        volume = AddNumber(voicePage, "H&angerő (0…100)", "Hangerő", 0, 100, settings.Volume);
        AddRow(voicePage, ActionButton("&Hang kipróbálása", () =>
            Try(() => narrator.ReadTest(null, BuildSettings()))));
        AddRow(voicePage, ActionButton("Próba &leállítása", () => Try(narrator.StopSpeaking)));
        AddRow(Body, voicePage);

        clipboardPage = CreateColumn();
        clipboardPage.Dock = DockStyle.Top;
        AddRow(clipboardPage, Caption(firstRun ? "2/2 – Vágólap és szöveg" : "Vágólap és szöveg", heading: true));
        readClipboard = Option("&Vágólap-felolvasás", settings.ClipboardReadingEnabled);
        switchLanguage = Option("Automatikus nyelv&váltás", settings.AutoLanguageSwitchingEnabled);
        cleanTextractor = Option("&Textractor/KiriKiri metaadat-szűrés", settings.TextractorMetadataCleanupEnabled);
        AddRow(clipboardPage, readClipboard);
        AddRow(clipboardPage, switchLanguage);
        AddRow(clipboardPage, cleanTextractor);
        var advanced = CreateColumn();
        advanced.Dock = DockStyle.Top;
        AddRow(clipboardPage, ActionButton("Olvasási késleltetés és újrapróbálkozás", () =>
            advanced.Visible = !advanced.Visible));
        readDelay = AddNumber(advanced, "Olvasási késleltetés (ms)", "Olvasási késleltetés", 0, 1000,
            settings.ClipboardReadDelayMilliseconds);
        retries = AddNumber(advanced, "Próbálkozások száma", "Próbálkozások száma", 1, 50, settings.ClipboardReadRetryCount);
        retryDelay = AddNumber(advanced, "Próbálkozások közti idő (ms)", "Próbálkozások közti idő", 10, 1000,
            settings.ClipboardReadRetryDelayMilliseconds);
        AddRow(clipboardPage, advanced);
        advanced.Visible = false;
        AddRow(Body, clipboardPage);

        next = ActionButton("&Tovább", () => ShowPage(clipboard: true));
        back = ActionButton("&Vissza", () => ShowPage(clipboard: false));
        save = ActionButton("&Mentés", Save);
        var cancel = ActionButton("Mé&gse", () => DialogResult = DialogResult.Cancel);
        CancelButton = cancel;
        AddRow(Body, next);
        AddRow(Body, back);
        AddRow(Body, save);
        AddRow(Body, cancel);

        if (firstRun)
        {
            ShowPage(clipboard: false);
        }
        else
        {
            next.Visible = back.Visible = false;
            AcceptButton = save;
        }

        ActiveControl = picker.Languages;
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (firstRun && DialogResult != DialogResult.OK)
        {
            narrator.StopSpeaking();
        }

        base.OnFormClosing(e);
    }

    private void ShowPage(bool clipboard)
    {
        voicePage.Visible = next.Visible = !clipboard;
        clipboardPage.Visible = back.Visible = save.Visible = clipboard;
        AcceptButton = clipboard ? save : next;
        ActiveControl = clipboard ? readClipboard : picker.Languages;
    }

    private void Save()
    {
        if (Try(() => narrator.SaveSettings(BuildSettings())))
        {
            DialogResult = DialogResult.OK;
        }
    }

    private SpeechConfiguration BuildSettings() => narrator.Settings with
    {
        BaseVoiceName = picker.SelectedVoice.Name,
        Rate = (int)rate.Value,
        Volume = (int)volume.Value,
        ClipboardReadingEnabled = readClipboard.Checked,
        AutoLanguageSwitchingEnabled = switchLanguage.Checked,
        TextractorMetadataCleanupEnabled = cleanTextractor.Checked,
        ClipboardReadDelayMilliseconds = (int)readDelay.Value,
        ClipboardReadRetryCount = (int)retries.Value,
        ClipboardReadRetryDelayMilliseconds = (int)retryDelay.Value
    };

    private static NumericUpDown AddNumber(TableLayoutPanel table, string label, string name, int min, int max, int value)
    {
        var number = new NumericUpDown
        {
            AccessibleName = name,
            Minimum = min,
            Maximum = max,
            Value = value,
            Width = 140
        };
        AddField(table, label, number);
        return number;
    }
}
