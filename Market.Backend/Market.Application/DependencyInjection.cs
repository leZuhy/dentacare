using Market.Application.Common.Behaviors;
using Market.Application.Modules.Appointments.Common;
using Market.Application.Modules.Billing.Payments.Common;
using Market.Application.Modules.Loyalty.Common;
using Microsoft.Extensions.DependencyInjection;
using System.Reflection;

namespace Market.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        var assembly = Assembly.GetExecutingAssembly();

        // MediatR only from the Application layer
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(assembly));

        // FluentValidation from the Application layer
        services.AddValidatorsFromAssembly(assembly);

        // Pipeline behaviors (npr. ValidationBehavior)
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));

        // TimeProvider — if used by handlers
        services.AddSingleton(TimeProvider.System);

        // Shared slot rules for booking and rescheduling (#58)
        services.AddScoped<AppointmentSlotChecker>();

        // Loyalty points for a payment (#24), used by simulated and later Stripe payment
        services.AddScoped<LoyaltyPointsService>();

        // State of the card payment, saves a paid Stripe session (#86)
        services.AddScoped<StripePaymentService>();

        return services;
    }
}