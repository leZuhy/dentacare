using Market.Application.Modules.Dashboard.Queries.GetAdminDashboard;
using Market.Application.Modules.Dashboard.Queries.GetPatientDashboard;
using Market.Shared.Constants;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Market.API.Controllers;

[Route("api/dashboard")]
[ApiController]
public sealed class DashboardController(ISender sender) : ControllerBase
{
    [HttpGet("patient")]
    [Authorize(Policy = PolicyNames.Patient)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<GetPatientDashboardQueryDto>> GetPatient(CancellationToken ct)
    {
        return await sender.Send(new GetPatientDashboardQuery(), ct);
    }

    [HttpGet("admin")]
    [Authorize(Policy = PolicyNames.Admin)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<GetAdminDashboardQueryDto>> GetAdmin(CancellationToken ct)
    {
        return await sender.Send(new GetAdminDashboardQuery(), ct);
    }
}