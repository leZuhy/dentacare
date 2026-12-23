using Market.Application.Modules.Clinic.ClinicSettings.Commands.Update;
using Market.Application.Modules.Clinic.ClinicSettings.Queries.Get;
using Market.Shared.Constants;
using Market.Shared.Dtos;
using Microsoft.AspNetCore.Mvc;

namespace Market.API.Controllers;

[Route("api/clinic-settings")]
[ApiController]
public sealed class ClinicSettingsController(ISender sender) : ControllerBase
{
    /// <summary>
    /// Business settings of the clinic. Patients and dentists need them too (e.g. the cancellation deadline).
    /// </summary>
    [HttpGet]
    [Authorize(Policy = PolicyNames.AnyRole)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<GetClinicSettingsQueryDto>> Get(CancellationToken ct)
    {
        return await sender.Send(new GetClinicSettingsQuery(), ct);
    }

    /// <summary>
    /// Changes the business settings of the clinic.
    /// </summary>
    [HttpPut]
    [Authorize(Policy = PolicyNames.Admin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorDto), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult> Update([FromBody] UpdateClinicSettingsCommand command, CancellationToken ct)
    {
        await sender.Send(command, ct);
        return NoContent();
    }
}
