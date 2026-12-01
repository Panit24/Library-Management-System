using Library.Api.Auth;
using Library.Api.Configuration;
using Library.Application.Circulation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Library.Api.Controllers;

/// <summary>Borrowing and returning (circulation).</summary>
[ApiController]
[Route(ApiRoutes.Base + "/loans")]
[Produces("application/json")]
public sealed class LoansController(ILoanService loanService) : ControllerBase
{
    /// <summary>Member self-service: borrow any available copy of a title. 409 when none is available,
    /// the borrowing limit is reached, or the member already holds this title.</summary>
    [HttpPost("borrow")]
    [Authorize(Policy = Policies.RequireMember)]
    [ProducesResponseType<LoanDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<LoanDto>> Borrow(BorrowRequest request, CancellationToken ct)
    {
        var loan = await loanService.BorrowAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = loan.Id }, loan);
    }

    /// <summary>Librarian desk: lend a specific copy (by id or scanned barcode) to a user.</summary>
    [HttpPost]
    [Authorize(Policy = Policies.RequireStaff)]
    [ProducesResponseType<LoanDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<LoanDto>> Assign(AssignLoanRequest request, CancellationToken ct)
    {
        var loan = await loanService.AssignAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = loan.Id }, loan);
    }

    /// <summary>Returns a loan: members their own, staff any. The copy becomes Available again. 409 if already returned.</summary>
    [HttpPost("{id:long}/return")]
    [ProducesResponseType<LoanDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<LoanDto> Return(long id, CancellationToken ct) => loanService.ReturnAsync(id, ct);

    /// <summary>A single loan: members their own, staff any.</summary>
    [HttpGet("{id:long}")]
    [ProducesResponseType<LoanDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<LoanDto> Get(long id, CancellationToken ct) => loanService.GetAsync(id, ct);
}
