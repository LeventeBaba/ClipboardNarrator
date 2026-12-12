using ClipboardNarrator;

namespace ClipboardNarrator.Desktop;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        try
        {
            using var instance = NarratorInstance.TryAcquire();
            if (instance is null)
            {
                MessageBox.Show("A ClipboardNarrator már fut. A nyitott ablakban kezelheted.",
                    "ClipboardNarrator", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using var narrator = new NarratorSession();
            if (narrator.Voices.Count == 0)
            {
                throw new InvalidOperationException(
                    "A Windowsban telepíts legalább egy asztali felolvasóhangot, majd indítsd újra az alkalmazást.");
            }

            if (narrator.RequiresSetup)
            {
                using var setup = new SettingsForm(narrator, firstRun: true);
                if (setup.ShowDialog() != DialogResult.OK)
                {
                    return;
                }
            }

            Application.Run(new MainForm(narrator));
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "ClipboardNarrator – Hiba", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
