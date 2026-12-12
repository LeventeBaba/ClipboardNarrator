using System.Diagnostics;
using ClipboardNarrator;

namespace ClipboardNarrator.Desktop;

internal sealed class DictionaryForm : NarratorWindow
{
    private readonly NarratorSession narrator;
    private readonly Label status;
    private readonly ListBox rules;
    private readonly Button edit;
    private readonly Button remove;

    public DictionaryForm(NarratorSession narrator) : base("ClipboardNarrator – Szótár és kiejtési szabályok")
    {
        this.narrator = narrator;
        rules = new ListBox
        {
            AccessibleName = "Egyéni kiejtési szabályok",
            Dock = DockStyle.Top,
            IntegralHeight = false,
            HorizontalScrollbar = true,
            Height = 150
        };
        edit = ActionButton("&Szerkesztés", () => EditRule(SelectedRule));
        remove = ActionButton("&Törlés", RemoveRule);
        rules.SelectedIndexChanged += (_, _) => edit.Enabled = remove.Enabled = SelectedRule is not null;
        rules.DoubleClick += (_, _) =>
        {
            if (SelectedRule is { } rule)
            {
                EditRule(rule);
            }
        };

        AddRow(Body, Caption("Egyéni kiejtési szabályok", heading: true));
        AddRow(Body, rules);
        AddRow(Body, ActionButton("Új &szabály", () => EditRule(null)));
        AddRow(Body, edit);
        AddRow(Body, remove);
        AddRow(Body, Caption("Importált romaji szótár", heading: true));
        status = Caption("");
        AddRow(Body, status);
        AddRow(Body, ActionButton("&JSON importálása", Import));
        AddRow(Body, ActionButton("Szótár &újratöltése", () =>
        {
            narrator.ReloadDictionary();
            RefreshStatus();
        }));
        AddRow(Body, ActionButton("&Adatmappa megnyitása", () => Try(() =>
            Process.Start(new ProcessStartInfo(NarratorSession.DataDirectory) { UseShellExecute = true }))));
        var close = ActionButton("&Bezárás", Close);
        CancelButton = close;
        AddRow(Body, close);
        RefreshRules();
        RefreshStatus();
    }

    private PhraseVoiceOverride? SelectedRule => (rules.SelectedItem as RuleChoice)?.Rule;

    private void EditRule(PhraseVoiceOverride? rule)
    {
        using var editor = new RuleForm(narrator, rule);
        if (editor.ShowDialog(this) == DialogResult.OK)
        {
            RefreshRules(editor.SavedRule);
        }
    }

    private void RemoveRule()
    {
        if (SelectedRule is { } rule && MessageBox.Show(this, $"Törlöd ezt a szabályt?\n{rule.Term}",
                "Szabály törlése", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2)
            == DialogResult.Yes && Try(() => narrator.RemoveOverride(rule)))
        {
            RefreshRules();
        }
    }

    private void Import()
    {
        using var picker = new OpenFileDialog
        {
            Title = "Importálandó romaji szótár",
            Filter = "JSON-szótár (*.json)|*.json",
            InitialDirectory = NarratorSession.DataDirectory,
            CheckFileExists = true
        };
        if (picker.ShowDialog(this) == DialogResult.OK &&
            MessageBox.Show(this, "A kiválasztott JSON-ra cseréled az importált szótárat?", "Szótár importálása",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2)
                == DialogResult.Yes && Try(() => narrator.ImportDictionary(picker.FileName)))
        {
            RefreshStatus();
        }
    }

    private void RefreshStatus() => status.Text =
        $"{Path.GetFileName(narrator.DictionaryPath)}\n{narrator.DictionaryStatus}";

    private void RefreshRules(PhraseVoiceOverride? selected = null)
    {
        rules.Items.Clear();
        foreach (var rule in narrator.Settings.ExplicitOverrides)
        {
            int index = rules.Items.Add(new RuleChoice(rule));
            if (rule == selected)
            {
                rules.SelectedIndex = index;
            }
        }

        edit.Enabled = remove.Enabled = SelectedRule is not null;
    }

    private sealed record RuleChoice(PhraseVoiceOverride Rule)
    {
        public override string ToString() => $"{Rule.Term} → {Rule.VoiceName}";
    }
}
