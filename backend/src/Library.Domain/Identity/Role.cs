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

    public static IReadOnlyList<string> All { get; } = [Admin, Librarian, Member];

    public static short ToId(string roleName) => roleName switch
    {
        Admin => Role.AdminId,
        Librarian => Role.LibrarianId,
        Member => Role.MemberId,
        _ => throw new ArgumentOutOfRangeException(nameof(roleName), roleName, "Unknown role."),
    };

    public static string FromId(short roleId) => roleId switch
    {
        Role.AdminId => Admin,
        Role.LibrarianId => Librarian,
        Role.MemberId => Member,
        _ => throw new ArgumentOutOfRangeException(nameof(roleId), roleId, "Unknown role id."),
    };

    /// <summary>Librarians and administrators share the "staff" capabilities (Librarian / Administrator in the requirements).</summary>
    public static bool IsStaff(string? roleName) => roleName is Admin or Librarian;
}
