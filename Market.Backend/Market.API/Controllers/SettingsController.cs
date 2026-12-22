using Market.Application.Modules.Settings.Commands.UpdateMyUserSettings;
using Market.Application.Modules.Settings.Queries.GetMyUserSettings;
using Market.Shared.Constants;
using Market.Shared.Dtos;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Market.API.Controllers
{
    [Route("api/settings")]
    [ApiController]
    [Authorize(Policy = PolicyNames.AnyRole)]
    public sealed class SettingsController(ISender sender) : ControllerBase
    {
        /// <summary>
        /// Theme and language of the logged-in user. Default values if nothing is saved yet.
        /// </summary>
        [HttpGet("me")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        public async Task<ActionResult<GetMyUserSettingsQueryDto>> GetMe(CancellationToken ct)
        {
            return await sender.Send(new GetMyUserSettingsQuery(), ct);
        }

        /// <summary>
        /// Saves theme and language of the logged-in user.
        /// </summary>
        [HttpPut("me")]
        [ProducesResponseType(StatusCodes.Status204NoContent)]
        [ProducesResponseType(typeof(ErrorDto), StatusCodes.Status400BadRequest)]
        [ProducesResponseType(StatusCodes.Status401Unauthorized)]
        [ProducesResponseType(typeof(ErrorDto), StatusCodes.Status409Conflict)]
        public async Task UpdateMe([FromBody] UpdateMyUserSettingsCommand command, CancellationToken ct)
        {
            await sender.Send(command, ct);
        }
    }
}
