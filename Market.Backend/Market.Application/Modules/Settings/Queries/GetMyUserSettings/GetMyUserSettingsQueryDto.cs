namespace Market.Application.Modules.Settings.Queries.GetMyUserSettings;

public sealed class GetMyUserSettingsQueryDto
{
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public required ThemePreference Theme { get; init; }
    public required string Language { get; init; }
}