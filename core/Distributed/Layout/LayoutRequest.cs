using GodotRL.Distributed.Calibration;

namespace GodotRL.Distributed.Layout;

/// <summary>
/// What a run asks a layout for, once its sessions are built: the key a calibrated layout is valid for (the scene and the
/// hash of its behaviors' signatures, among others) and the strictest update budget of its behaviors
/// (<see cref="CalibrationBudget.Strictest"/>), so no behavior's update grows past its Steps per update.
/// </summary>
public readonly record struct LayoutRequest(LayoutKey Key, CalibrationBudget Budget);
