using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Application.Modules.Ratings.DentistRatings.Queries.GetByAppointment;

public sealed class GetDentistRatingByAppointmentQuery : IRequest<GetDentistRatingByAppointmentQueryDto>
{
    public int AppointmentId { get; set; }
}
