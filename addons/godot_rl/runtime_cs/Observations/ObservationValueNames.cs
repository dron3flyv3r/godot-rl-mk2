using System.Collections.Generic;
using System.Globalization;

namespace GodotRL;

/// <summary>
/// The names a key's values get in the agent's row, as the GDScript writer names them: the key's name for one value,
/// <c>name/0</c>, <c>name/1</c>, … for several. A C# sensor's writer and declaration both name values this way.
/// </summary>
internal static class ObservationValueNames
{
    public static void Append(List<string> into, string name, int size)
    {
        if (size == 1) into.Add(name);
        else
            for (int i = 0; i < size; i++) into.Add($"{name}/{i.ToString(CultureInfo.InvariantCulture)}");
    }
}
