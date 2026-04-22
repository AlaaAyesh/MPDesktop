namespace AlMohasebPro.Desktop;

static class Program
{
    private const string SingleInstanceMutexName = @"Global\AlMohasebPro.Desktop.SingleInstance";

    /// <summary>
    ///  The main entry point for the application.
    /// </summary>
    [STAThread]
    static void Main()
    {
        using var mutex = new System.Threading.Mutex(true, SingleInstanceMutexName, out var isFirstInstance);
        if (!isFirstInstance)
        {
            MessageBox.Show(
                "التطبيق يعمل بالفعل. مسموح نسخة واحدة فقط.",
                "المحاسب المحترف",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return;
        }

        // To customize application configuration such as set high DPI settings or default font,
        // see https://aka.ms/applicationconfiguration.
        ApplicationConfiguration.Initialize();
        Application.Run(new Form1());
    }    
}