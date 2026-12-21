namespace GodotRL.Distributed.Calibration;

/// <summary>
/// The layout numbers set by hand while the others are calibrated (<see cref="CalibrationSettings.FixedWorkers"/>,
/// <see cref="CalibrationSettings.FixedCopies"/>); null is calibrated. A calibration held them in every trial, so its
/// layout answers only for the same numbers: part of what a cached layout is valid for.
/// </summary>
public readonly record struct FixedNumbers(int? Workers, int? Copies)
{
    /// <summary>Nothing set by hand: calibration picks both numbers.</summary>
    public static FixedNumbers None => default;
}
