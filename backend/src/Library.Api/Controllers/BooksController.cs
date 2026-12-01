using Library.Api.Auth;
using Library.Api.Configuration;
using Library.Application.Catalog;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Library.Api.Controllers;

/// <summary>Book titles and their physical copies. Reading: any signed-in user. Changing: staff only.</summary>
[ApiController]
[Route(ApiRoutes.Base + "/books")]
[Produces("application/json")]
public sealed class BooksController(IBookService bookService) : ControllerBase
{
    /// <summary>Full details of a title: authors, categories, availability and every copy with its shelf.</summary>
    [HttpGet("{id:long}")]
    [ProducesResponseType<BookDetailsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<BookDetailsDto> Get(long id, CancellationToken ct) => bookService.GetAsync(id, ct);

    /// <summary>Catalogues a new title, optionally with its first physical copies.</summary>
    [HttpPost]
    [Authorize(Policy = Policies.RequireStaff)]
    [ProducesResponseType<BookDetailsDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<BookDetailsDto>> Create(CreateBookRequest request, CancellationToken ct)
    {
        var book = await bookService.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = book.Id }, book);
    }

    [HttpPut("{id:long}")]
    [Authorize(Policy = Policies.RequireStaff)]
    [ProducesResponseType<BookDetailsDto>(StatusCodes.Status200OK)]
    public Task<BookDetailsDto> Update(long id, UpdateBookRequest request, CancellationToken ct) =>
        bookService.UpdateAsync(id, request, ct);

    /// <summary>Removes a title from the catalog (soft delete: loan history is preserved). 409 while a copy is on loan.</summary>
    [HttpDelete("{id:long}")]
    [Authorize(Policy = Policies.RequireStaff)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(long id, CancellationToken ct)
    {
        await bookService.DeleteAsync(id, ct);
        return NoContent();
    }

    /// <summary>Adds a physical copy (barcode + shelf) to a title.</summary>
    [HttpPost("{id:long}/copies")]
    [Authorize(Policy = Policies.RequireStaff)]
    [ProducesResponseType<BookDetailsDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<BookDetailsDto>> AddCopy(long id, NewCopyRequest request, CancellationToken ct)
    {
        var book = await bookService.AddCopyAsync(id, request, ct);
        return CreatedAtAction(nameof(Get), new { id }, book);
    }
}

/// <summary>Physical copies: move between shelves, mark Maintenance / Lost / Available, or withdraw.</summary>
[ApiController]
[Route(ApiRoutes.Base + "/copies")]
[Produces("application/json")]
[Authorize(Policy = Policies.RequireStaff)]
public sealed class CopiesController(IBookService bookService) : ControllerBase
{
    [HttpPut("{id:long}")]
    [ProducesResponseType<BookDetailsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public Task<BookDetailsDto> Update(long id, UpdateCopyRequest request, CancellationToken ct) =>
        bookService.UpdateCopyAsync(id, request, ct);

    [HttpDelete("{id:long}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(long id, CancellationToken ct)
    {
        await bookService.DeleteCopyAsync(id, ct);
        return NoContent();
    }
}
