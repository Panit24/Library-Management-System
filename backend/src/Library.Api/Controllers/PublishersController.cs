using Library.Api.Auth;
using Library.Api.Configuration;
using Library.Application.Catalog;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Library.Api.Controllers;

/// <summary>Publishers. Reading: any signed-in user. Changing: staff only. Deleting a publisher still in use returns 409.</summary>
[ApiController]
[Route(ApiRoutes.Base + "/publishers")]
[Produces("application/json")]
public sealed class PublishersController(IPublisherService service) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<PublisherDto>> List(CancellationToken ct) => service.ListAsync(ct);

    [HttpGet("{id:long}")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public Task<PublisherDto> Get(long id, CancellationToken ct) => service.GetAsync(id, ct);

    [HttpPost]
    [Authorize(Policy = Policies.RequireStaff)]
    [ProducesResponseType<PublisherDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<PublisherDto>> Create(SavePublisherRequest request, CancellationToken ct)
    {
        var created = await service.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:long}")]
    [Authorize(Policy = Policies.RequireStaff)]
    public Task<PublisherDto> Update(long id, SavePublisherRequest request, CancellationToken ct) => service.UpdateAsync(id, request, ct);

    [HttpDelete("{id:long}")]
    [Authorize(Policy = Policies.RequireStaff)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(long id, CancellationToken ct)
    {
        await service.DeleteAsync(id, ct);
        return NoContent();
    }
}
