using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Application.Modules.Settings.Commands.UpdateMyUserSettings;

public sealed class UpdateMyUserSettingsCommandHandler(IAppDbContext ctx, IAppCurrentUser currentUser) 
    : IRequestHandler<UpdateMyUserSettingsCommand>
{
    public async Task Handle(UpdateMyUserSettingsCommand request, CancellationToken ct)
    {
        var userId = currentUser.UserId
            ?? throw new MarketUnauthorizedException("Korisnik nije prijavljen.");

        var settings = await ctx.UserSettings
            .FirstOrDefaultAsync(x => x.UserId == userId,ct);

        if(settings is null)
        {
            settings = new UserSettingsEntity { UserId = userId };
            ctx.UserSettings.Add(settings);
        }

        settings.Theme = request.Theme;
        settings.Language = request.Language;

        await ctx.SaveChangesAsync(ct);
    }
}
