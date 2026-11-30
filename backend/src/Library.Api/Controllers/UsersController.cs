using Library.Api.Auth;
using Library.Api.Configuration;
using Library.Application.Common.Models;
using Library.Application.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Library.Api.Controllers;

/// <summary>User administration. Staff can look users up (e.g. to assign a book); only admins can create or change accounts.</summary>
[ApiController]
[Route(ApiRoutes.Base + "/users")]
[Produces("application/json")]
[Authorize(Policy = Policies.RequireStaff)]
public sealed class UsersController(IUserService userService) : ControllerBase
{
    /// <summary>Searches users by name or email (paged).</summary>
    [HttpGet]
    public Task<PagedResult<UserDto>> Search([FromQuery] UserSearchCriteria criteria, CancellationToken cancellationToken) =>
        userService.SearchAsync(criteria, cancellationToken);

    [HttpGet("{id:long}")]
    [ProducesResponseType<UserDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<UserDto> GetById(long id, CancellationToken cancellationToken) => userService.GetByIdAsync(id, cancellationToken);

    /// <summary>Creates an account with any role (e.g. a librarian). Admin only.</summary>
    [HttpPost]
    [Authorize(Policy = Policies.RequireAdmin)]
    [ProducesResponseType<UserDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<UserDto>> Create(CreateUserRequest request, CancellationToken cancellationToken)
    {
        var user = await userService.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = user.Id }, user);
    }

    /// <summary>Changes a user's role and/or active flag. Admin only.</summary>
    [HttpPatch("{id:long}")]
    [Authorize(Policy = Policies.RequireAdmin)]
    [ProducesResponseType<UserDto>(StatusCodes.Status200OK)]
    public Task<UserDto> Update(long id, UpdateUserRequest request, CancellationToken cancellationToken) =>
        userService.UpdateAsync(id, request, cancellationToken);
}
