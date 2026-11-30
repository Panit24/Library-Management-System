namespace Library.Infrastructure.Persistence;

/// <summary>Strongly typed database settings, validated when the application starts (fail fast).</summary>
public sealed class DatabaseOptions
{
    public const string ConnectionStringName = "LibraryDb";

    public string ConnectionString { get; set; } = string.Empty;
}
