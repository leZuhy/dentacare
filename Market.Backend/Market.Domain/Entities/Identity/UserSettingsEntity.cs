using Market.Domain.Common;
using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Domain.Entities.Identity;

/// <summary>
/// App settings of one user (1:1 with MarketUser).
/// A user without a row has the default settings.
/// </summary>
public sealed class UserSettingsEntity : BaseEntity
{
    public const ThemePreference DefaultTheme = ThemePreference.System;
    public const string DefaultLanguage = "bs";

    public int UserId { get; set; }
    public MarketUserEntity User { get; set; } = null!;

    public ThemePreference Theme { get; set; } = DefaultTheme;
    public string Language { get; set; } = DefaultLanguage;

    public static class Constraints
    {
        public const int LanguageMaxLength = 10;
    }
}
