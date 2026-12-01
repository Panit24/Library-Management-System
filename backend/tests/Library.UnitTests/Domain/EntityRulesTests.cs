using Library.Domain.Catalog;
using Library.Domain.Identity;

namespace Library.UnitTests.Domain;

public class EntityRulesTests
{
    [Fact]
    public void User_normalizes_email_and_tracks_state()
    {
        var user = new User("  Ann.Lee@Example.COM ", "hash", " Ann ", " Lee ", Role.MemberId);

        user.Email.ShouldBe("ann.lee@example.com");
        user.FullName.ShouldBe("Ann Lee");
        user.IsActive.ShouldBeTrue();

        user.Deactivate();
        user.IsActive.ShouldBeFalse();
        user.Activate();
        user.ChangeRole(Role.AdminId);
        user.ChangePasswordHash("new-hash");

        user.IsActive.ShouldBeTrue();
        user.RoleId.ShouldBe(Role.AdminId);
        user.PasswordHash.ShouldBe("new-hash");
        Should.Throw<ArgumentException>(() => user.ChangePasswordHash(" "));
    }

    [Theory]
    [InlineData("Admin", (short)1)]
    [InlineData("Librarian", (short)2)]
    [InlineData("Member", (short)3)]
    public void Role_names_and_ids_map_both_ways(string name, short id)
    {
        RoleNames.ToId(name).ShouldBe(id);
        RoleNames.FromId(id).ShouldBe(name);
    }

    [Fact]
    public void Staff_roles_are_admin_and_librarian_only()
    {
        RoleNames.IsStaff(RoleNames.Admin).ShouldBeTrue();
        RoleNames.IsStaff(RoleNames.Librarian).ShouldBeTrue();
        RoleNames.IsStaff(RoleNames.Member).ShouldBeFalse();
        RoleNames.IsStaff(null).ShouldBeFalse();
        Should.Throw<ArgumentOutOfRangeException>(() => RoleNames.ToId("Superuser"));
    }

    [Fact]
    public void Lookup_entities_normalize_their_input()
    {
        new Shelf(" a-01 ", " Fiction ", " ", null).ShouldSatisfyAllConditions(
            s => s.Code.ShouldBe("A-01"),
            s => s.Name.ShouldBe("Fiction"),
            s => s.Floor.ShouldBeNull());
        new Category(" Sci-Fi ", " SCIENCE-FICTION ").Slug.ShouldBe("science-fiction");
        new Author("  ", "Homer").ShouldSatisfyAllConditions(a => a.FirstName.ShouldBeNull(), a => a.FullName.ShouldBe("Homer"));
        new Publisher(" Tor ").Name.ShouldBe("Tor");
        Should.Throw<ArgumentException>(() => new Author("X", ""));
    }

    [Fact]
    public void Book_categories_are_reconciled_without_duplicates()
    {
        var book = new Book("9780441172719", "Dune", 1, 1965, null);
        var scifi = WithId(new Category("Sci-Fi", "sci-fi"), 1);
        var classic = WithId(new Category("Classic", "classic"), 2);

        book.SetCategories([scifi, scifi]);
        book.Categories.Count.ShouldBe(1);

        book.SetCategories([classic]);
        book.Categories.ShouldBe([classic]);
    }

    /// <summary>Entities get their id from the database; unsaved ones all have Id 0, so tests assign one.</summary>
    private static T WithId<T>(T entity, long id)
        where T : Library.Domain.Common.Entity
    {
        typeof(Library.Domain.Common.Entity).GetProperty(nameof(Library.Domain.Common.Entity.Id))!.SetValue(entity, id);
        return entity;
    }
}
