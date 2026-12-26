namespace GodotRL.Config;

/// <summary>Why a setting cannot hold a value, as the user reads it. The owner of the setting gives it its diagnostic code.</summary>
internal readonly record struct SettingFault(string Message, bool IsOutOfRange = false);
