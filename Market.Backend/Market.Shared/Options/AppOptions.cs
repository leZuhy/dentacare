using System.ComponentModel.DataAnnotations;

namespace Market.Shared.Options;

/// <summary>
/// "App" section: settings of the application itself.
/// </summary>
public sealed class AppOptions
{
    public const string SectionName = "App";

    /// <summary>
    /// Languages a user can pick, e.g. ["bs", "en"].
    /// Each needs a translation file on the frontend.
    /// </summary>
    [MinLength(1)]
    public string[] SupportedLanguages { get; init; } = [];
}