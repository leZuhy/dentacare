using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Application.Modules.Public.Queries.ListDentistRatings;

/// <summary>
/// Public reviews of one dentist, newest first.
/// Query string: ?paging.page=1&amp;paging.pageSize=10
/// </summary>
public sealed class ListPublicDentistRatingsQuery : BasePagedQuery<ListPublicDentistRatingsQueryDto>
{
    public int DentistId { get; set; }
}
