namespace Market.Application.Modules.Dashboard.Queries.GetPatientDashboard;

/// <summary>
/// Dashboard of the logged-in patient. No parameters: the patient comes from the token.
/// </summary>
public sealed class GetPatientDashboardQuery : IRequest<GetPatientDashboardQueryDto>
{
}