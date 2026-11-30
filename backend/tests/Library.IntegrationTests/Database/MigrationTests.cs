using Library.Domain.Identity;
using Library.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Library.IntegrationTests.Database;

[Collection(ApiCollection.Name)]
public class MigrationTests(ApiFixture fixture)
{
    [Fact]
    public async Task All_migrations_are_applied_and_reference_roles_exist()
    {
        await using var db = fixture.Database.CreateDbContext();

        (await db.Database.GetPendingMigrationsAsync()).ShouldBeEmpty();
        var roles = await db.Roles.OrderBy(r => r.Id).Select(r => r.Name).ToListAsync();
        roles.ShouldBe([RoleNames.Admin, RoleNames.Librarian, RoleNames.Member]);
    }
}
