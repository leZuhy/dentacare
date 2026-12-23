using Market.Application.Modules.Appointments.Commands.Cancel;
using Market.Application.Modules.Appointments.Commands.Complete;
using Market.Application.Modules.Appointments.Commands.Create;
using Market.Application.Modules.Appointments.Commands.Reschedule;
using Market.Application.Modules.Appointments.Queries.GetMyById;
using Market.Application.Modules.Appointments.Queries.ListMy;
using Market.Application.Modules.Appointments.Queries.GetDentistSchedule;
using Market.Application.Modules.Appointments.Queries.ListRescheduleFreeSlots;
using Market.Application.Modules.Billing.Invoices.Queries.GetAppointmentInvoice;
using Market.Application.Modules.Billing.Payments.Commands.Pay;
using Market.Application.Modules.Ratings.DentistRatings.Commands.Upsert;
using Market.Application.Modules.Ratings.DentistRatings.Queries.GetByAppointment;
using Market.Shared.Constants;
using Market.Shared.Dtos;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using static System.Net.Mime.MediaTypeNames;
using Market.Application.Modules.Billing.Invoices.Commands.ChangeCurrency;
using Market.Application.Modules.Billing.Payments.Commands.CreateStripeCheckout;
using Market.Application.Modules.Billing.Payments.Commands.CancelStripePayment;
using Market.Application.Modules.Billing.Payments.Commands.ConfirmStripePayment;
using Market.Application.Modules.Billing.Payments.Common;

namespace Market.API.Controllers;

[Route("api/appointments")]
[ApiController]
public sealed class AppointmentsController(ISender sender) : ControllerBase
{
    /// <summary>
    /// The logged-in patient books one service with one dentist, at the start of a free slot.
    /// </summary>
    [HttpPost]
    [Authorize(Policy = PolicyNames.Patient)]
    [ProducesResponseType(typeof(CreateAppointmentCommandDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ErrorDto), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorDto), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorDto), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CreateAppointmentCommandDto>> Create([FromBody] CreateAppointmentCommand command, CancellationToken ct)
    {
        var result = await sender.Send(command, ct);
        return StatusCode(StatusCodes.Status201Created, result);
    }

    /// <summary>Appointments of the logged-in patient (paging, period, status).</summary>
    [HttpGet("my")]
    [Authorize(Policy = PolicyNames.Patient)]
    [ProducesResponseType(typeof(PageResult<ListMyAppointmentsQueryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorDto), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<PageResult<ListMyAppointmentsQueryDto>>> ListMy(
        [FromQuery] ListMyAppointmentsQuery query,
        CancellationToken ct)
    {
        return await sender.Send(query, ct);
    }

    /// <summary>One appointment of the logged-in patient. Somebody else's appointment -> 404.</summary>
    [HttpGet("my/{id:int}")]
    [Authorize(Policy = PolicyNames.Patient)]
    [ProducesResponseType(typeof(GetMyAppointmentByIdQueryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorDto), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<GetMyAppointmentByIdQueryDto>> GetMyById(int id, CancellationToken ct)
    {
        return await sender.Send(new GetMyAppointmentByIdQuery { Id = id }, ct);
    }

    /// <summary>Schedule of the logged-in dentist for one local day (working hours + own appointments).</summary>
    [HttpGet("schedule")]
    [Authorize(Policy =PolicyNames.Dentist)]
    [ProducesResponseType(typeof(GetDentistScheduleQueryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorDto),StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<GetDentistScheduleQueryDto>> GetDentistSchedule([FromQuery] GetDentistScheduleQuery query, CancellationToken ct)
    {
        return await sender.Send(query, ct);
    }

    [HttpPost("{id:int}/cancel")]
    [Authorize(Policy = PolicyNames.PatientOrDentist)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorDto), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorDto), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Cancel(int id, CancellationToken ct)
    {
        await sender.Send(new CancelAppointmentCommand { Id = id }, ct);
        return NoContent();
    }

    /// <summary>
    /// The logged-in patient moves own appointment to another free slot (same dentist and services).
    /// </summary>
    [HttpPost("{id:int}/reschedule")]
    [Authorize(Policy = PolicyNames.Patient)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorDto), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorDto), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorDto), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Reschedule(int id, [FromBody] RescheduleAppointmentCommand command, CancellationToken ct)
    {
        command.Id = id;
        await sender.Send(command, ct);
        return NoContent();
    }

    /// <summary>
    /// The logged-in dentist completes own appointment: findings, therapy and extra performed services.
    /// </summary>
    [HttpPost("{id:int}/complete")]
    [Authorize(Policy = PolicyNames.Dentist)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorDto), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorDto), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorDto), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Complete(int id, [FromBody] CompleteAppointmentCommand command, CancellationToken ct)
    {
        command.Id = id;
        await sender.Send(command, ct);
        return NoContent();
    }

    /// <summary>
    /// Free slots where the logged-in patient can move own appointment (same dentist, same duration).
    /// </summary>
    [HttpGet("{id:int}/free-slots")]
    [Authorize(Policy = PolicyNames.Patient)]
    [ProducesResponseType(typeof(List<ListRescheduleFreeSlotsQueryDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorDto), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorDto), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorDto), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<List<ListRescheduleFreeSlotsQueryDto>>> ListRescheduleFreeSlots(
        int id, [FromQuery] DateOnly fromDate, [FromQuery] DateOnly? toDate, CancellationToken ct)
    {
        return await sender.Send(new ListRescheduleFreeSlotsQuery
        {
            Id = id,
            FromDate = fromDate,
            ToDate = toDate
        }, ct);
    }

    /// <summary>
    /// Invoice of a completed appointment: patient and dentist only their own, admin any.
    /// </summary>
    [HttpGet("{id:int}/invoice")]
    [Authorize(Policy = PolicyNames.AnyRole)]
    [ProducesResponseType(typeof(GetAppointmentInvoiceQueryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorDto), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<GetAppointmentInvoiceQueryDto>> GetInvoice(int id, CancellationToken ct)
    {
        return await sender.Send(new GetAppointmentInvoiceQuery { AppointmentId = id }, ct);
    }

    /// <summary>
    /// The logged-in patient changes the currency of the unpaid invoice of own appointment.
    /// The server converts the total and locks the amount and rate on the invoice.
    /// </summary>
    [HttpPut("{id:int}/invoice/currency")]
    [Authorize(Policy = PolicyNames.Patient)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorDto), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorDto),StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorDto), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> ChangeInvoiceCurrency(int id, [FromBody] ChangeInvoiceCurrencyCommand command, CancellationToken ct)
    {
        command.AppointmentId = id;
        await sender.Send(command, ct);
        return NoContent();
    }

    /// <summary>
    /// The logged-in patient pays the invoice of own completed appointment in KM or EUR (simulated).
    /// </summary>
    [HttpPost("{id:int}/invoice/payment")]
    [Authorize(Policy = PolicyNames.Patient)]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ErrorDto), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorDto), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorDto), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<int>> PayInvoice(int id, [FromBody] PayInvoiceCommand command, CancellationToken ct)
    {
        command.AppointmentId = id;
        var paymentId = await sender.Send(command, ct);
        return StatusCode(StatusCodes.Status201Created, new { id = paymentId });
    }

    /// <summary>
    /// The logged-in patient starts a card payment (Stripe Checkout) for the unpaid invoice of own appointment.
    /// Returns the address of the Stripe payment page.
    /// </summary>
    [HttpPost("{id:int}/invoice/stripe-checkout")]
    [Authorize(Policy = PolicyNames.Patient)]
    [ProducesResponseType(typeof(CreateStripeCheckoutCommandDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorDto), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorDto), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<CreateStripeCheckoutCommandDto>> CreateStripeCheckout(int id, CancellationToken ct)
    {
        var result = await sender.Send(new CreateStripeCheckoutCommand { AppointmentId = id }, ct);
        return Ok(result);
    }

    /// <summary>
    /// Asks Stripe about the card payment of the logged-in patient's invoice and saves it if it is paid.
    /// Called after returning from Stripe and whenever an invoice with a started card payment is opened.
    /// </summary>
    [HttpPost("{id:int}/invoice/stripe-confirm")]
    [Authorize(Policy = PolicyNames.Patient)]
    [ProducesResponseType(typeof(StripePaymentStateDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorDto), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorDto), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<StripePaymentStateDto>> ConfirmStripePayment(int id, CancellationToken ct)
    {
        return await sender.Send(new ConfirmStripePaymentCommand { AppointmentId = id }, ct);
    }

    /// <summary>
    /// The logged-in patient gives up the started card payment. The session is closed on Stripe.
    /// </summary>
    [HttpPost("{id:int}/invoice/stripe-cancel")]
    [Authorize(Policy = PolicyNames.Patient)]
    [ProducesResponseType(typeof(StripePaymentStateDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorDto), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorDto), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<StripePaymentStateDto>> CancelStripePayment(int id, CancellationToken ct)
    {
        return await sender.Send(new CancelStripePaymentCommand { AppointmentId = id }, ct);
    }

    /// <summary>
    /// The logged-in patient rates the dentist for own completed appointment.
    /// First rating → 201 { id }, change of the existing rating → 204.
    /// </summary>
    [HttpPut("{id:int}/rating")]
    [Authorize(Policy = PolicyNames.Patient)]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorDto), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ErrorDto), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ErrorDto), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> UpsertRating(int id, UpsertDentistRatingCommand command, CancellationToken ct)
    {
        command.AppointmentId = id;
        var result = await sender.Send(command, ct);

        if (result.IsCreated)
            return StatusCode(StatusCodes.Status201Created, new {id = result.Id});

        return NoContent();
    }

    /// <summary>
    /// Rating of an appointment: patient and dentist only their own, admin any.
    /// No rating yet → 404.
    /// </summary>
    [HttpGet("{id:int}/rating")]
    [Authorize(Policy = PolicyNames.AnyRole)]
    [ProducesResponseType(typeof(GetDentistRatingByAppointmentQueryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorDto), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<GetDentistRatingByAppointmentQueryDto>> GetRating(int id, CancellationToken ct)
    {
        return await sender.Send(new GetDentistRatingByAppointmentQuery { AppointmentId = id }, ct);
    }
}
