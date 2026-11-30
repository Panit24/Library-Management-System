namespace Library.Application.Common.Interfaces;

/// <summary>
/// The authenticated caller, abstracted away from HTTP. The Api layer implements it from JWT claims;
/// unit tests substitute it. Business rules like "members may only return their own loans" use it.
/// </summary>
public interface ICurrentUser
{
    bool IsAuthenticated { get; }

    long? UserId { get; }

    string? Role { get; }

    bool IsStaff { get; }

    /// <summary>The caller's id; throws if the request is anonymous (programming error: endpoint not protected).</summary>
    long RequireUserId();
}
