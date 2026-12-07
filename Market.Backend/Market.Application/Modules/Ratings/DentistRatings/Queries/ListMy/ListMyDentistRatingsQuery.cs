using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Application.Modules.Ratings.DentistRatings.Queries.ListMy;

// <summary>
/// Ratings of the logged-in dentist's appointments, newest first, with the average and count.
/// Query string: ?paging.page=1&amp;paging.pageSize=10
/// </summary>
public sealed class ListMyDentistRatingsQuery : IRequest<ListMyDentistRatingsQueryDto>
{
    public PageRequest Paging { get; init; } = new();
}
