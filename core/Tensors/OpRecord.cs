namespace GodotRL.Tensors;

/// <summary>One recorded op, for autograd and tracing. A struct: no allocation per op.</summary>
public readonly record struct OpRecord(OpKind Kind, OpArgs Args);
