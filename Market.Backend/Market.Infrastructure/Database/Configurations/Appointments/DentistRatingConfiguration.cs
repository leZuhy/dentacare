using Market.Domain.Entities.Appointments;
using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Infrastructure.Database.Configurations.Appointments;

public sealed class DentistRatingConfiguration : IEntityTypeConfiguration<DentistRatingEntity>
{
    public void Configure(EntityTypeBuilder<DentistRatingEntity> builder)
    {
        builder
            .ToTable("DentistRatings");

        builder
            .Property(x => x.Comment)
            .HasMaxLength(DentistRatingEntity.Constraints.CommentMaxLength);

        builder
            .HasOne(x => x.Appointment)
            .WithOne(x => x.Rating)
            .HasForeignKey<DentistRatingEntity>(x => x.AppointmentId)
            .OnDelete(DeleteBehavior.Restrict);

        // 1:1 - one appointment has at most one (not deleted) rating.
        // Also protects against two first ratings of the same appointment at the same moment.
        builder
            .HasIndex(x => x.AppointmentId)
            .IsUnique()
            .HasFilter("[IsDeleted] = 0");
    }
}
