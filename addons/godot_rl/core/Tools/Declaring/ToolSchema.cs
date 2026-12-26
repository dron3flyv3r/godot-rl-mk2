using System;
using System.Collections.Generic;
using System.Reflection;

namespace GodotRL.Tools;

/// <summary>One <c>[Input]</c> property.</summary>
public sealed record ToolInputEntry(string Name, string Label, PropertyInfo Property, ToolInputKind Kind, bool IsOptional, bool IsList, bool Follow);

/// <summary>One <c>[Option]</c> property.</summary>
public sealed record ToolOptionEntry(string Name, string Label, PropertyInfo Property, ToolOptionKind Kind, bool IsOptional, OptionAttribute Attribute);

/// <summary>One <c>[ToolAction]</c> method.</summary>
public sealed record ToolActionEntry(string Name, string Label, MethodInfo Method);

/// <summary>What a tool class declares, read once by reflection. Names are the C# names.</summary>
public sealed record ToolSchema(Type ToolType, IReadOnlyList<ToolInputEntry> Inputs, IReadOnlyList<ToolOptionEntry> Options, IReadOnlyList<ToolActionEntry> Actions);
