using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace GodotRL.Tools;

/// <summary>The option's property and the tool's loaded inputs, for kinds whose candidates come from them (a layer of this model).</summary>
public sealed record ToolOptionContext(PropertyInfo Property, IReadOnlyList<object> Inputs)
{
    /// <summary>The inputs of one type, those inside a list input too, in declaration order.</summary>
    internal IEnumerable<T> InputsOf<T>() =>
        Inputs.SelectMany(input => input switch
        {
            T one => [one],
            IEnumerable<T> several => several,
            _ => Enumerable.Empty<T>(),
        });
}
