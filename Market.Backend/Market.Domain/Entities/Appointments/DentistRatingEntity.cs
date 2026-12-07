using Market.Domain.Common;
using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Domain.Entities.Appointments;

/// <summary>
/// A patient's rating of the dentist for one completed appointment (1:1 with Appointment).
/// The dentist and the patient are read through the appointment.
/// </summary>
public sealed class DentistRatingEntity : BaseEntity
{
    public int AppointmentId { get; set; }
    public AppointmentEntity Appointment { get; set; } = null!;

    public int Score { get; set; } // 1-5
    public string? Comment { get; set; }

    public static class Constraints
    {
        public const int ScoreMin = 1;
        public const int ScoreMax = 5;
        public const int CommentMaxLength = 1000;
    }
}
