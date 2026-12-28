namespace PropertyOS.Domain.Enums;

/// <summary>
/// Defines how an organization's late fees are calculated.
/// </summary>
public enum LateFeeCalculationType
{
    /// <summary>
    /// Applies a fixed monetary amount to an overdue balance.
    /// </summary>
    Flat,

    /// <summary>
    /// Calculates a percentage of the overdue balance.
    /// </summary>
    Percentage
}
