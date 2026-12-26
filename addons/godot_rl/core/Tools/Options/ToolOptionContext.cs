using System.Collections.Generic;
using System.Reflection;

namespace GodotRL.Tools;

/// <summary>
/// The option's property and the tool's loaded inputs, for kinds whose candidates come from them (a layer of this model). The inputs are in
/// declaration order, each value of a list input on its own: <c>Inputs.OfType&lt;ModelNetwork&gt;()</c> finds every model.
/// </summary>
public sealed record ToolOptionContext(PropertyInfo Property, IReadOnlyList<object> Inputs);
