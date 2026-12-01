using Library.Api.Configuration;
using Library.Application.Circulation;
using Microsoft.AspNetCore.Mvc;

namespace Library.Api.Controllers;

/// <summary>Role-aware landing-page summary.</summary>
[ApiController]
[Route(ApiRoutes.Base + "/dashboard")]
[Produces("application/json")]
public sealed class DashboardController(IHistoryService historyService) : ControllerBase
{
    /// <summary>Members: their loans, overdue and due-soon counts. Staff: inventory and circulation statistics.</summary>
    [HttpGet("summary")]
    [ProducesResponseType<DashboardSummaryDto>(StatusCodes.Status200OK)]
    public Task<DashboardSummaryDto> Summary(CancellationToken ct) => historyService.GetDashboardAsync(ct);
}
