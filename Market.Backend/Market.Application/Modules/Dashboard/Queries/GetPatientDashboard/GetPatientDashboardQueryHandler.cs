using Market.Application.Modules.Loyalty.Common;
using Market.Domain.Entities.Appointments;
using Market.Domain.Entities.Billing;
using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Text;

namespace Market.Application.Modules.Dashboard.Queries.GetPatientDashboard;

/// <summary>
/// Dashboard of the logged-in patient: appointments in the next 24 h, the next appointment,
/// loyalty progress and the number of unpaid invoices. Everything is filtered by the user from the token (IDOR).
/// </summary>
public sealed class GetPatientDashboardQueryHandler(IAppDbContext ctx, IAppCurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<GetPatientDashboardQuery, GetPatientDashboardQueryDto>
{
    private static readonly TimeSpan UpcomingWindow = TimeSpan.FromHours(24);

    // the same columns for the 24 h list and for the next appointment
    private static readonly Expression<Func<AppointmentEntity, PatientDashboardAppointmentDto>> ToAppointmentDto =
        x => new PatientDashboardAppointmentDto
        {
            Id = x.Id,
            StartUtc = x.StartUtc,
            EndUtc = x.EndUtc,
            DentistFullName = x.Dentist.User.Firstname + " " + x.Dentist.User.Lastname,
            DentalServiceNames = x.Services
                .Where(s => !s.IsDeleted)
                .OrderBy(s => s.Id)
                .Select(s => s.DentalService.Name)
                .ToList()
        };


    public async Task<GetPatientDashboardQueryDto> Handle(GetPatientDashboardQuery request, CancellationToken ct)
    {
        var userId = currentUser.UserId
            ?? throw new MarketUnauthorizedException("Korisnik nije prijavljen.");

        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;


        // 2. own scheduled appointments from now on (IDOR in the query);
        //    global filters off so a deleted dentist doesn't hide the row, our own deleted rows excluded by hand
        var scheduledFromNow = ctx.Appointments
            .AsNoTracking()
            .IgnoreQueryFilters()
            .Where(x => !x.IsDeleted
                && x.Patient.UserId == userId
                && !x.Patient.IsDeleted
                && x.Status == AppointmentStatus.Scheduled
                && x.StartUtc >= nowUtc)
            .OrderBy(x => x.StartUtc)
            .ThenBy(x => x.Id);

        var upcomingAppointments = await scheduledFromNow
            .Where(x => x.StartUtc < nowUtc + UpcomingWindow)
            .Select(ToAppointmentDto)
            .ToListAsync(ct);

        var nextAppointment = await scheduledFromNow
            .Select(ToAppointmentDto)
            .FirstOrDefaultAsync(ct);


        // 3. loyalty: current tier from the account, next tier from all tiers
        var account = await ctx.LoyaltyAccounts
            .AsNoTracking()
            .Where(x => x.Patient.UserId == userId)
            .Select(x => new
            {
                x.PointsBalance,
                x.LifetimePoints,
                TierName = x.Tier.Name,
                TierMinPoints = x.Tier.MinPoints,
            })
            .FirstOrDefaultAsync(ct);

        PatientDashboardLoyaltyDto? loyalty = null;

        if(account is not null)
        {
            var tiers = await ctx.LoyaltyTiers.AsNoTracking().ToListAsync(ct);
            var nextTier = LoyaltyTierResolver.ResolveNext(tiers, account.TierMinPoints);

            loyalty = new PatientDashboardLoyaltyDto
            {
                TierName = account.TierName,
                CurrentTierMinPoints = account.TierMinPoints,
                PointsBalance = account.PointsBalance,
                NextTierName = nextTier?.Name,
                PointsToNextTier = nextTier is null ? null : Math.Max(0, nextTier.MinPoints - account.LifetimePoints)
            };
        }

        // 4. unpaid invoices of own appointments
        var unpaidInvoiceCount = await ctx.Invoices
            .CountAsync(x => x.Appointment.Patient.UserId == userId
            && x.Status == InvoiceStatus.Unpaid, ct);

        return new GetPatientDashboardQueryDto
        {
            UpcomingAppointments = upcomingAppointments,
            NextAppointment = nextAppointment,
            Loyalty = loyalty,
            UnpaidInvoiceCount = unpaidInvoiceCount
        };
    }
}
