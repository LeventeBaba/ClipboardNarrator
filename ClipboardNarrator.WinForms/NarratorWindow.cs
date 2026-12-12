namespace ClipboardNarrator.Desktop;

internal abstract class NarratorWindow : Form
{
    private static readonly Font HeadingFont = new("Segoe UI", 22, FontStyle.Bold);

    protected NarratorWindow(string title)
    {
        Text = title;
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.Font;
        BackColor = SystemColors.Window;
        ForeColor = SystemColors.WindowText;

        var viewport = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        Body = CreateColumn();
        Body.Dock = DockStyle.Top;
        Body.Padding = new Padding(20);
        viewport.Controls.Add(Body);
        Controls.Add(viewport);
        Shown += (_, _) =>
        {
            var area = Screen.FromControl(this).WorkingArea;
            Size = new Size(Math.Min(LogicalToDeviceUnits(815), area.Width),
                Math.Min(LogicalToDeviceUnits(735), area.Height));
            Location = new Point(area.Left + (area.Width - Width) / 2, area.Top + (area.Height - Height) / 2);
        };
    }

    protected TableLayoutPanel Body { get; }

    protected static TableLayoutPanel CreateColumn()
    {
        var table = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        return table;
    }

    protected static void AddRow(TableLayoutPanel table, Control control)
    {
        int row = table.RowCount++;
        table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        table.Controls.Add(control, 0, row);
    }

    protected static Label Caption(string text, bool heading = false)
    {
        var label = new Label
        {
            Text = text,
            AutoSize = true,
            Dock = DockStyle.Top,
            Margin = new Padding(3, 5, 3, 8)
        };
        if (heading)
        {
            label.Font = HeadingFont;
        }

        return label;
    }

    protected static Button ActionButton(string text, Action action)
    {
        var button = new Button
        {
            Text = text,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(8, 5, 8, 5),
            Margin = new Padding(3, 5, 8, 5),
            UseVisualStyleBackColor = true
        };
        button.Click += (_, _) => action();
        return button;
    }

    protected static CheckBox Option(string text, bool value) => new()
    {
        Text = text,
        Checked = value,
        AutoSize = true,
        Dock = DockStyle.Top,
        Margin = new Padding(3, 6, 3, 6)
    };

    protected static void AddField(TableLayoutPanel table, string label, Control field)
    {
        AddRow(table, Caption(label));
        AddRow(table, field);
    }

    protected bool Try(Action action)
    {
        try
        {
            action();
            return true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "ClipboardNarrator – Hiba", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }
    }
}
