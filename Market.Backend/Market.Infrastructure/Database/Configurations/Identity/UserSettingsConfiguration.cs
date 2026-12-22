using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Infrastructure.Database.Configurations.Identity;

public sealed class UserSettingsConfiguration : IEntityTypeConfiguration<UserSettingsEntity>
{
    public void Configure(EntityTypeBuilder<UserSettingsEntity> builder)
    {
        builder
            .ToTable("UserSettings");

        builder
            .Property(x => x.Language)
            .IsRequired()
            .HasMaxLength(UserSettingsEntity.Constraints.LanguageMaxLength);

        builder
            .HasOne(x => x.User)
            .WithOne()
            .HasForeignKey<UserSettingsEntity>(x => x.UserId)
            .OnDelete(DeleteBehavior.Restrict);


        builder
            .HasIndex(x => x.UserId)
            .IsUnique()
            .HasFilter("[IsDeleted] = 0");
    }
}
