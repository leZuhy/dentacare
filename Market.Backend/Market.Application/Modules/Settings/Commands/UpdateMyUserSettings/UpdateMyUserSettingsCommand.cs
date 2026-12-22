namespace Market.Application.Modules.Settings.Commands.UpdateMyUserSettings;

/// <summary>
/// Saves theme and language of the logged-in user.
/// Creates the settings row if it doesn't exist, otherwise changes the same row.
/// Body: { "theme": "Dark", "language": "bs" }
/// </summary>
public sealed class UpdateMyUserSettingsCommand : IRequest
{
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public ThemePreference Theme { get; init; }
    public string Language { get; init; } = string.Empty;
}