using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Application.Modules.Settings.Queries.GetMyUserSettings;

public sealed class GetMyUserSettingsQueryHandler(IAppDbContext ctx, IAppCurrentUser currentUser)
    : IRequestHandler<GetMyUserSettingsQuery,GetMyUserSettingsQueryDto>
{
    public async Task<GetMyUserSettingsQueryDto> Handle(GetMyUserSettingsQuery request, CancellationToken ct)
    {
        var userId = currentUser.UserId
            ?? throw new MarketUnauthorizedException("Korisnik nije prijavljen.");

        var settings = await ctx.UserSettings
            .AsNoTracking()
            .Where(x => x.UserId == userId)
            .Select(x => new GetMyUserSettingsQueryDto
            {
                Theme = x.Theme,
                Language = x.Language
            })
            .FirstOrDefaultAsync(ct);

        return settings ?? new GetMyUserSettingsQueryDto
        {
            Language = UserSettingsEntity.DefaultLanguage,
            Theme = UserSettingsEntity.DefaultTheme
        };
    }
}
