using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Library.Infrastructure.Persistence;

/// <summary>
/// Used only by the "dotnet ef" CLI (migrations add / database update / migrations script).
/// Reads the connection string from the LIBRARY_DB_CONNECTION environment variable and falls back
/// to the local development database (local trust auth, no password, so nothing secret is committed).
/// </summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<LibraryDbContext>
{
    private const string LocalDevelopmentConnection =
        "Host=localhost;Port=5432;Database=library-management-system;Username=postgres";

    public LibraryDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("LIBRARY_DB_CONNECTION") ?? LocalDevelopmentConnection;
        var builder = new DbContextOptionsBuilder<LibraryDbContext>();
        LibraryDbContextOptions.Configure(builder, connectionString, TimeProvider.System);
        return new LibraryDbContext(builder.Options);
    }
}
