namespace GodotRL.Tools.BuiltIn;

sealed record HealthFinding(HealthCheck Check, HealthReading Reading)
{
    public bool NeedsALook => Reading.Level >= HealthLevel.Warning;
}
