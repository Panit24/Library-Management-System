using System.Net;
using Library.Application.Catalog;
using Library.Application.Common.Models;
using Library.Application.Identity;
using Library.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Library.IntegrationTests.Database;

/// <summary>
/// database/seed.sql is what Docker loads for demos: prove it runs on a freshly migrated database, is
/// idempotent, and that its demo accounts (BCrypt hashes generated outside .NET) really work.
/// </summary>
public class SeedScriptTests : IAsyncLifetime
{
    private readonly PostgresDatabase _database = new();

    public Task InitializeAsync() => _database.InitializeAsync();

    public Task DisposeAsync() => _database.DisposeAsync();

    [Fact]
    public async Task Seed_script_is_idempotent_and_its_demo_accounts_can_sign_in()
    {
        var script = await File.ReadAllTextAsync(RepositoryFile("database", "seed.sql"));

        await ExecuteAsync(script);
        var firstCounts = await CountsAsync();
        await ExecuteAsync(script); // running twice must not duplicate anything
        var secondCounts = await CountsAsync();

        firstCounts.ShouldBe(secondCounts);
        firstCounts.ShouldBe((Users: 4, Books: 23, Copies: 29, Loans: 5));

        await using var factory = new LibraryApiFactory(_database.ConnectionString);
        using var client = factory.CreateClient();
        foreach (var (email, password) in new[] { ("admin@library.local", "Admin123!"), ("librarian@library.local", "Librarian123!"), ("alice@library.local", "Member123!") })
        {
            var login = await client.PostJsonAsync("/api/v1/auth/login", new { email, password });
            login.StatusCode.ShouldBe(HttpStatusCode.OK, $"seed account {email} should be able to sign in");
        }

        // And the seeded data is coherent with the API: Sci-Fi AND Fantasy → Dragonflight.
        var auth = await (await client.PostJsonAsync("/api/v1/auth/login", new { email = "alice@library.local", password = "Member123!" })).ReadAsAsync<AuthResponse>();
        client.DefaultRequestHeaders.Authorization = new("Bearer", auth.AccessToken);
        await using var db = CreateContext();
        var scifi = await db.Categories.Where(c => c.Slug == "science-fiction").Select(c => c.Id).SingleAsync();
        var fantasy = await db.Categories.Where(c => c.Slug == "fantasy").Select(c => c.Id).SingleAsync();
        var result = await (await client.GetAsync($"/api/v1/books?categoriesAll={scifi}&categoriesAll={fantasy}")).ReadAsAsync<PagedResult<BookSummaryDto>>();
        result.Items.Single().Title.ShouldBe("Dragonflight");
    }

    private Library.Infrastructure.Persistence.LibraryDbContext CreateContext() => _database.CreateDbContext();

    private async Task<(int Users, int Books, int Copies, int Loans)> CountsAsync()
    {
        await using var db = CreateContext();
        return (await db.Users.CountAsync(), await db.Books.CountAsync(), await db.BookCopies.CountAsync(), await db.Loans.CountAsync());
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(_database.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>Finds a file relative to the repository root (works locally and inside the Docker test image).</summary>
    internal static string RepositoryFile(params string[] parts)
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var candidate = Path.Combine([dir.FullName, .. parts]);
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new FileNotFoundException($"Could not locate {Path.Combine(parts)} above {AppContext.BaseDirectory}.");
    }
}
