using System.ComponentModel.DataAnnotations;

namespace Market.Shared.Options;

/// <summary>
/// "AuthRateLimit" section: how often one IP address can call login, register and forgot-password.
/// </summary>
public sealed class AuthRateLimitOptions
{
    public const string SectionName = "AuthRateLimit";

    /// <summary>Allowed requests in one window, for each of the three actions separately.</summary>
    [Range(1, 100000)]
    public int PermitLimit { get; init; }

    /// <summary>Length of the window. The counter starts from zero again after it.</summary>
    [Range(1, 3600)]
    public int WindowSeconds { get; init; }
}
