using System.Collections.Generic;
using System.Reflection;

namespace GodotRL.Tools;

/// <summary>The option's property and the tool's loaded inputs, for kinds whose candidates come from them (a layer of this model).</summary>
public sealed record ToolOptionContext(PropertyInfo Property, IReadOnlyList<object> Inputs);
