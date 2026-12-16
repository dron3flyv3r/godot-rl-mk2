namespace GodotRL.Config;

/// <summary>
/// Base of the config records a slot chooses between. A slot is a <c>[Hyper]</c> property typed as an abstract record
/// that derives from this one (<c>OptimizerConfig</c>); each kind is a concrete record with a public parameterless
/// constructor and a <c>public static readonly PartTraits Traits</c>. The catalog finds the kinds, the schema reads and
/// writes whichever one the slot holds, and the generated Inspector offers every kind as a resource.
/// </summary>
public abstract record PartConfig;
