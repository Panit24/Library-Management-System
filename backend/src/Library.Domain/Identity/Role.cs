namespace Library.Domain.Identity;

/// <summary>
/// Reference data: the three roles of the system. Rows are inserted by the initial migration
/// with fixed ids so code and database always agree.
/// </summary>
public sealed class Role
{
    public const short AdminId = 1;
    public const short LibrarianId = 2;
    public const short MemberId = 3;

    public Role(short id, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Id = id;
        Name = name;
    }

    public short Id { get; private set; }

    public string Name { get; private set; }
}

/// <summary>Role names as they appear in the JWT "role" claim.</summary>
public static class RoleNames
{
    public const string Admin = "Admin";
    public const string Librarian = "Librarian";
    public const string Member = "Member";
}
