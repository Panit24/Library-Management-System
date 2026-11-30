using System.Net;
using Library.Application.Common.Models;
using Library.Application.Identity;
using Library.Domain.Identity;
using Library.IntegrationTests.Infrastructure;

namespace Library.IntegrationTests.Auth;

/// <summary>Role-based access control matrix for user administration.</summary>
[Collection(ApiCollection.Name)]
public class AuthorizationTests(ApiFixture fixture)
{
    private const string Users = "/api/v1/users";

    [Theory]
    [InlineData(RoleNames.Member, HttpStatusCode.Forbidden)]
    [InlineData(RoleNames.Librarian, HttpStatusCode.OK)]
    [InlineData(RoleNames.Admin, HttpStatusCode.OK)]
    public async Task Only_staff_can_search_users(string role, HttpStatusCode expected)
    {
        var (client, _) = await fixture.CreateAuthenticatedClientAsync(role);
        using (client)
        {
            (await client.GetAsync($"{Users}?search=test")).StatusCode.ShouldBe(expected);
        }
    }

    [Fact]
    public async Task Anonymous_callers_get_401_not_403()
    {
        using var client = fixture.CreateClient();

        (await client.GetAsync(Users)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData(RoleNames.Member)]
    [InlineData(RoleNames.Librarian)]
    public async Task Non_admins_cannot_create_accounts(string role)
    {
        var (client, _) = await fixture.CreateAuthenticatedClientAsync(role);
        using (client)
        {
            var response = await client.PostJsonAsync(Users, NewStaffRequest());
            response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }
    }

    [Fact]
    public async Task Admin_creates_a_librarian_who_can_then_log_in_with_staff_rights()
    {
        var (admin, _) = await fixture.CreateAuthenticatedClientAsync(RoleNames.Admin);
        using (admin)
        {
            var request = NewStaffRequest();
            var created = await (await admin.PostJsonAsync(Users, request)).ReadAsAsync<UserDto>();

            created.Role.ShouldBe(RoleNames.Librarian);
            using var librarian = await fixture.CreateClientForAsync(new TestUser(created.Id, request.email, request.password, RoleNames.Librarian));
            (await librarian.GetAsync(Users)).StatusCode.ShouldBe(HttpStatusCode.OK);
        }
    }

    [Fact]
    public async Task Admin_can_deactivate_a_user_who_then_cannot_log_in()
    {
        var (admin, _) = await fixture.CreateAuthenticatedClientAsync(RoleNames.Admin);
        var member = await fixture.CreateUserAsync(RoleNames.Member);
        using (admin)
        {
            var updated = await (await admin.PatchJsonAsync($"{Users}/{member.Id}", new { isActive = false })).ReadAsAsync<UserDto>();
            updated.IsActive.ShouldBeFalse();

            using var anonymous = fixture.CreateClient();
            (await anonymous.PostJsonAsync("/api/v1/auth/login", new { email = member.Email, password = member.Password }))
                .StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }
    }

    [Fact]
    public async Task Admin_cannot_demote_or_deactivate_themselves()
    {
        var (admin, self) = await fixture.CreateAuthenticatedClientAsync(RoleNames.Admin);
        using (admin)
        {
            (await admin.PatchJsonAsync($"{Users}/{self.Id}", new { isActive = false })).StatusCode.ShouldBe(HttpStatusCode.Conflict);
            (await admin.PatchJsonAsync($"{Users}/{self.Id}", new { role = "Member" })).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        }
    }

    [Fact]
    public async Task Staff_user_search_is_paged_and_filterable_by_role()
    {
        var (librarian, _) = await fixture.CreateAuthenticatedClientAsync(RoleNames.Librarian);
        await fixture.CreateUserAsync(RoleNames.Member);
        using (librarian)
        {
            var page = await (await librarian.GetAsync($"{Users}?role=Member&pageSize=2&page=1")).ReadAsAsync<PagedResult<UserDto>>();

            page.Items.Count.ShouldBeLessThanOrEqualTo(2);
            page.Items.ShouldAllBe(u => u.Role == RoleNames.Member);
            page.TotalCount.ShouldBeGreaterThanOrEqualTo(1);
        }
    }

    [Fact]
    public async Task Invalid_paging_returns_400()
    {
        var (librarian, _) = await fixture.CreateAuthenticatedClientAsync(RoleNames.Librarian);
        using (librarian)
        {
            (await librarian.GetAsync($"{Users}?pageSize=1000")).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        }
    }

    private static (string email, string password, string firstName, string lastName, string role) NewStaffRequestTuple() =>
        ($"staff-{Guid.NewGuid():N}@test.local", "Librarian1", "New", "Librarian", RoleNames.Librarian);

    private static StaffRequest NewStaffRequest()
    {
        var t = NewStaffRequestTuple();
        return new StaffRequest(t.email, t.password, t.firstName, t.lastName, t.role);
    }

    private sealed record StaffRequest(string email, string password, string firstName, string lastName, string role);
}
