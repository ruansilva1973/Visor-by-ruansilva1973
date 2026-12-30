using System.Threading;
using Visor.Service.Services;
using Visor.Studio;

const string MutexName = @"Local\VisorByRuansilva1973_SingleInstance";
bool createdNew;
using var mutex = new Mutex(initiallyOwned: true, name: MutexName, out createdNew);

if (!createdNew)
{
    MessageBox.Show(
        "Visor by ruansilva1973 já está em execução.",
        "Visor",
        MessageBoxButtons.OK,
        MessageBoxIcon.Information);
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
finally
{
    if (createdNew)
    {
        try { mutex.ReleaseMutex(); } catch { }
    }
}
