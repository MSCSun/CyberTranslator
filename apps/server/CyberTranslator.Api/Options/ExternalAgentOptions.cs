namespace CyberTranslator.Api.Options;

public sealed class ExternalAgentOptions
{
    public const string SectionName = "ExternalAgent";

    public string PythonPath { get; set; } = "python";
    public string ScriptPath { get; set; } = "";
    public string CursorHome { get; set; } = @"D:\cursor3.5";
    public string RelayExe { get; set; } = @"D:\cursor-windows\版本3\续杯工具.exe";
    public string OutputRoot { get; set; } = @"D:\cursor-jobs";
    public string CursorApiKey { get; set; } = "";
    public string Model { get; set; } = "composer-2.5";
    public int TimeoutSeconds { get; set; } = 1800;
    public bool StartCursor { get; set; }
}
