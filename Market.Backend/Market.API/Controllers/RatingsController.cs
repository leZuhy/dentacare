using Market.Application.Modules.Ratings.DentistRatings.Queries.ListMy;
using Market.Shared.Constants;
using Market.Shared.Dtos;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Market.API.Controllers;

[Route("api/ratings")]
[ApiController]
[Authorize(Policy = PolicyNames.Dentist)]
public sealed class RatingsController(ISender sender) : ControllerBase
{
    /// <summary>
    /// Ratings of the logged-in dentist's appointments, newest first, with the average and count of all of them.
    /// </summary>
    [HttpGet("my")]
    [ProducesResponseType(typeof(ListMyDentistRatingsQueryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorDto), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<ListMyDentistRatingsQueryDto>> ListMy([FromQuery] ListMyDentistRatingsQuery query, CancellationToken ct)
    {
        return await sender.Send(query, ct);
    }
}