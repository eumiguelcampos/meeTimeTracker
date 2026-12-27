namespace meeTimeTracker;

static class Program
{
    [STAThread]
    static void Main()
    {
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (s, e) => Log.Escrever("UI: " + e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (s, e) => Log.Escrever("FATAL: " + e.ExceptionObject);
        ApplicationConfiguration.Initialize();
        Application.Run(new Form1());
    }
}
