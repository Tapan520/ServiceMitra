namespace ServiceMitra.Data;

public sealed class MySqlOptions
{
    public string ConnectionString { get; set; } = string.Empty;
    public bool SkipInitializationOnStartupFailure { get; set; } = true;
}
