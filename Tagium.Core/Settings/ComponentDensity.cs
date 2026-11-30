namespace Tagium.Core.Settings;

/// <summary>
/// How tall/heavy interactive rows and controls are. <see cref="Compact"/> is the
/// default compact desktop sizing; <see cref="Comfortable"/> raises hit targets and
/// row heights without changing fonts or layout algorithms.
/// </summary>
public enum ComponentDensity
{
    Compact,
    Comfortable
}
