using System.Runtime.InteropServices;
using System.Threading;
using Visor.Service.Services;
using Visor.Studio;

internal static class Program
{
    private const string MutexName = @"Local\VisorByRuansilva1973_SingleInstance";
    private const int HWND_BROADCAST = 0xffff;
    private static readonly int WM_SHOW_VISOR = RegisterWindowMessage("WM_SHOW_VISOR_BY_RUANSILVA1973");

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
    private static extern int RegisterWindowMessage(string lpString);

    [DllImport("user32.dll")]
    private static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    internal static int ShowWindowMessageId => WM_SHOW_VISOR;

    [STAThread]
    private static void Main()
    {
        using var mutex = new Mutex(initiallyOwned: true, name: MutexName, out bool createdNew);
        if (!createdNew)
        {
            PostMessage((IntPtr)HWND_BROADCAST, WM_SHOW_VISOR, IntPtr.Zero, IntPtr.Zero);
            return;
        }

        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) =>
        {
            VisorLogger.Write("studio.log", "ERROR", $"ThreadException: {e.Exception}");
            MessageBox.Show(e.Exception.Message, "Visor by ruansilva1973", MessageBoxButtons.OK, MessageBoxIcon.Error);
        };
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            VisorLogger.Write("studio.log", "FATAL", $"UnhandledException: {e.ExceptionObject}");

        try
        {
            VisorLogger.Write("studio.log", "INFO", "Iniciando Visor.Studio.");
            ApplicationConfiguration.Initialize();
            Application.Run(new MainForm());
        }
        catch (Exception ex)
        {
            var logPath = VisorLogger.GetLogPath("studio.log");
            VisorLogger.Write("studio.log", "FATAL", ex.ToString());
            MessageBox.Show($"{ex.Message}\n\nLog: {logPath}", "Erro ao iniciar Visor.Studio", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
