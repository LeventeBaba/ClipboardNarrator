using ClipboardNarrator;

namespace ClipboardNarrator.Desktop;

internal sealed class RuleForm : NarratorWindow
{
    public RuleForm(NarratorSession narrator, PhraseVoiceOverride? previous)
        : base(previous is null ? "Új kiejtési szabály" : "Kiejtési szabály szerkesztése")
    {
        var term = new TextBox
        {
            AccessibleName = "Szó vagy kifejezés",
            Dock = DockStyle.Top,
            Text = previous?.Term ?? ""
        };
        var picker = new VoicePicker(narrator.Voices, previous?.VoiceName ?? narrator.Settings.BaseVoiceName);
        var ignoreCase = Option("&Kis- és nagybetűk figyelmen kívül hagyása", previous?.IgnoreCase ?? true);
        var wholeWord = Option("&Csak teljes szó vagy kifejezés", previous?.MatchWholeWord ?? true);
        var error = Caption("");
        error.Visible = false;

        AddField(Body, "&Szó vagy kifejezés", term);
        AddField(Body, "&Nyelv", picker.Languages);
        AddField(Body, "&Hang", picker.Voices);
        AddRow(Body, ignoreCase);
        AddRow(Body, wholeWord);
        AddRow(Body, error);
        AcceptButton = ActionButton("&Mentés", () =>
        {
            if (string.IsNullOrWhiteSpace(term.Text))
            {
                error.Text = "Adj meg egy szót vagy kifejezést.";
                error.Visible = true;
                term.Focus();
                return;
            }

            var rule = new PhraseVoiceOverride(term.Text.Trim(), picker.SelectedVoice.Name,
                ignoreCase.Checked, wholeWord.Checked);
            if (Try(() => narrator.SaveOverride(rule, previous)))
            {
                SavedRule = rule;
                DialogResult = DialogResult.OK;
            }
        });
        CancelButton = ActionButton("Mé&gse", () => DialogResult = DialogResult.Cancel);
        AddRow(Body, (Button)AcceptButton);
        AddRow(Body, (Button)CancelButton);
        ActiveControl = term;
    }

    public PhraseVoiceOverride? SavedRule { get; private set; }
}
