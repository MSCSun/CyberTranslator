using SqlSugar;

namespace CyberTranslator.Infrastructure.Entities;

[SugarTable("ExternalAgentJob")]
public sealed class ExternalAgentJobEntity
{
    [SugarColumn(IsPrimaryKey = true)]
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    [SugarColumn(Length = 200, IsNullable = true)]
    public string? Title { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = false)]
    public string Prompt { get; set; } = string.Empty;

    /// <summary>0=Pending 1=Running 2=Succeeded 3=Failed</summary>
    public int Status { get; set; }

    [SugarColumn(Length = 1000, IsNullable = true)]
    public string? ResultPath { get; set; }

    [SugarColumn(Length = 1000, IsNullable = true)]
    public string? ResultDir { get; set; }

    [SugarColumn(Length = 500, IsNullable = true)]
    public string? ResultUrl { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? Error { get; set; }

    [SugarColumn(ColumnDataType = "nvarchar(max)", IsNullable = true)]
    public string? RawStdout { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [SugarColumn(IsNullable = true)]
    public DateTime? StartedAt { get; set; }

    [SugarColumn(IsNullable = true)]
    public DateTime? FinishedAt { get; set; }
}

[SugarTable("ExternalAgentSettings")]
public sealed class ExternalAgentSettingsEntity
{
    [SugarColumn(IsPrimaryKey = true, Length = 50)]
    public string Id { get; set; } = "default";

    [SugarColumn(Length = 500, IsNullable = true)]
    public string? PythonPath { get; set; }

    [SugarColumn(Length = 1000, IsNullable = true)]
    public string? ScriptPath { get; set; }

    [SugarColumn(Length = 1000, IsNullable = true)]
    public string? CursorHome { get; set; }

    [SugarColumn(Length = 1000, IsNullable = true)]
    public string? RelayExe { get; set; }

    [SugarColumn(Length = 1000, IsNullable = true)]
    public string? OutputRoot { get; set; }

    [SugarColumn(Length = 500, IsNullable = true)]
    public string? CursorApiKey { get; set; }

    [SugarColumn(Length = 100, IsNullable = true)]
    public string? Model { get; set; }

    public int? TimeoutSeconds { get; set; }

    public bool? StartCursor { get; set; }

    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

