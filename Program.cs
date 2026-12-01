namespace Glossa;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        // Μόνο ένα αντίγραφο της εφαρμογής κάθε φορά.
        using var mutex = new Mutex(initiallyOwned: true, @"Local\Glossa-SingleInstance", out var createdNew);
        if (!createdNew)
        {
            MessageBox.Show(UiText.T("Η Glossa τρέχει ήδη (δείτε το εικονίδιο δίπλα στο ρολόι).",
                                     "Glossa is already running (see the icon next to the clock)."),
                "Glossa", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        Application.ThreadException += (_, e) => Log.Write(e.Exception, "UI exception");
        ApplicationConfiguration.Initialize();
        Application.Run(new TrayContext());
    }
}
