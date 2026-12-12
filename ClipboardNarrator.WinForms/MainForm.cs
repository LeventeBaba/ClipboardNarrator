using ClipboardNarrator;

namespace ClipboardNarrator.Desktop;

internal sealed class MainForm : NarratorWindow
{
    private readonly NarratorSession narrator;
    private readonly Label clipboardState;
    private readonly Label selectedVoice;
    private readonly Label error;
    private readonly Button toggle;
    private readonly TextBox testText;

    public MainForm(NarratorSession narrator) : base("ClipboardNarrator – Vágólap-felolvasó")
    {
        this.narrator = narrator;
        clipboardState = Caption("", heading: true);
        selectedVoice = Caption("");
        error = Caption("");
        error.Visible = false;
        toggle = ActionButton("", ToggleReading);

        AddRow(Body, clipboardState);
        AddRow(Body, selectedVoice);
        AddRow(Body, error);
        AddRow(Body, toggle);
        AddRow(Body, ActionButton("Felolvasás &leállítása", () => Try(narrator.StopSpeaking)));
        AddRow(Body, ActionButton("&Beállítások", OpenSettings));
        AddRow(Body, ActionButton("&Szótár és kiejtési szabályok", OpenDictionary));

        testText = new TextBox
        {
            AccessibleName = "Teszt szöveg",
            Multiline = true,
            ScrollBars = ScrollBars.Vertical,
            Dock = DockStyle.Top,
            Height = 90
        };
        AddField(Body, "Teszt sz&öveg", testText);
        AddRow(Body, ActionButton("&Próba felolvasása", () => Try(() => narrator.ReadTest(testText.Text))));
        RefreshState();
        ActiveControl = toggle;
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        narrator.ErrorOccurred += ShowBackgroundError;
        Try(narrator.Start);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        narrator.ErrorOccurred -= ShowBackgroundError;
        base.OnFormClosed(e);
    }

    private void ToggleReading()
    {
        var current = narrator.Settings;
        if (Try(() => narrator.SaveSettings(current with { ClipboardReadingEnabled = !current.ClipboardReadingEnabled })))
        {
            RefreshState();
        }
    }

    private void OpenSettings()
    {
        using var settings = new SettingsForm(narrator, firstRun: false);
        if (settings.ShowDialog(this) == DialogResult.OK)
        {
            RefreshState();
        }
    }

    private void OpenDictionary()
    {
        using var dictionary = new DictionaryForm(narrator);
        dictionary.ShowDialog(this);
    }

    private void RefreshState()
    {
        var settings = narrator.Settings;
        clipboardState.Text = settings.ClipboardReadingEnabled
            ? "Vágólap-felolvasás bekapcsolva"
            : "Vágólap-felolvasás kikapcsolva";
        toggle.Text = settings.ClipboardReadingEnabled ? "Vágólap-&felolvasás kikapcsolása" : "Vágólap-&felolvasás bekapcsolása";
        selectedVoice.Text = $"Hang: {settings.BaseVoiceName}";
        error.Visible = false;
    }

    private void ShowBackgroundError(string message)
    {
        try
        {
            BeginInvoke(() =>
            {
                error.Text = message;
                error.Visible = true;
            });
        }
        catch (InvalidOperationException) when (!IsHandleCreated || IsDisposed)
        {
        }
    }
}
