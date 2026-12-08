using Market.Application.Modules.Billing.Invoices.Queries.List;
using Market.Application.Modules.Billing.Payments.Commands.Refund;
using Market.Shared.Constants;
using Market.Shared.Dtos;
using Market.Application.Modules.Billing.Invoices.Queries.ListMy;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Market.API.Controllers;

[Route("api/invoices")]
[ApiController]
public sealed class InvoicesController(ISender sender) : ControllerBase
{
    [HttpGet]
    [Authorize(Policy = PolicyNames.Admin)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorDto), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PageResult<ListInvoiceQueryDto>>> List([FromQuery] ListInvoiceQuery query, CancellationToken ct)
    {
        return await sender.Send(query, ct);
    }

    [HttpGet("my")]
    [Authorize(Policy = PolicyNames.Patient)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorDto), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PageResult<ListMyInvoiceQueryDto>>> ListMy([FromQuery] ListMyInvoiceQuery query, CancellationToken ct)
    {
        return await sender.Send(query, ct);
    }

    [HttpPost("{id:int}/refund")]
    [Authorize(Policy = PolicyNames.Admin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorDto), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorDto), StatusCodes.Status409Conflict)]
    public async Task<ActionResult> Refund(int id, CancellationToken ct)
    {
        await sender.Send(new RefundInvoiceCommand { InvoiceId = id }, ct);
        return NoContent();
    }
}
