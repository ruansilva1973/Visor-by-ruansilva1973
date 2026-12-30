using Visor.Service.Services;
using Visor.Studio;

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
