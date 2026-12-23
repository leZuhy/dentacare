using Market.Domain.Common;
using Market.Domain.Entities.Patients;
using System;
using System.Collections.Generic;
using System.Text;

namespace Market.Domain.Entities.Loyalty;

/// <summary>
/// Loyalty account of a patient (1:1). Every new patient gets one on the base tier (MinPoints = 0).
/// Points are never spent: LifetimePoints only grows and decides the tier, the tier gives the invoice discount.
/// </summary>
public sealed class LoyaltyAccountEntity : BaseEntity
{
    public int PatientId { get; set; }
    public PatientEntity Patient { get; set; } = null!;
    public int TierId { get; set; }
    public LoyaltyTierEntity Tier { get; set; } = null!;
    public int PointsBalance { get; set; }
    public int LifetimePoints { get; set; }

    /// <summary>
    /// Concurrency token: changed with every change of points or tier.
    /// Two such changes at the same moment: the second one is not saved (409), so no points are lost.
    /// </summary>
    public Guid Version { get; set; }
}
