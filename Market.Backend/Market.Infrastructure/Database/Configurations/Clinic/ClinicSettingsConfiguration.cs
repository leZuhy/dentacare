using Market.Domain.Entities.Clinic;

namespace Market.Infrastructure.Database.Configurations.Clinic;

public sealed class ClinicSettingsConfiguration : IEntityTypeConfiguration<ClinicSettingsEntity>
{
    public void Configure(EntityTypeBuilder<ClinicSettingsEntity> builder)
    {
        builder
            .ToTable("ClinicSettings");
    }
}
