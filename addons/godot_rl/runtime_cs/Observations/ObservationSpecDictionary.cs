using System;
using System.Collections.Generic;
using System.Linq;
using GodotRL.Bridge;
using GodotRL.Tensors;

namespace GodotRL.Observations;

/// <summary>
/// An <see cref="ObservationSpec"/> from the Dictionary form GDScript hands C# (<see cref="ObservationSpecKeys"/>): an agent
/// core's <c>observation_spec()</c> (what it writes) and a declaration's <c>to_spec()</c> (what it declares).
/// </summary>
internal static class ObservationSpecDictionary
{
    public static ObservationSpec Read(Godot.Collections.Dictionary spec)
    {
        int size = spec[ObservationSpecKeys.Size].AsInt32();
        var tensors = new List<ObservationKey>();
        int tensorSize = 0;
        foreach (var tensor in spec[ObservationSpecKeys.Tensors].AsGodotArray<Godot.Collections.Dictionary>())
        {
            int[] shape = tensor[ObservationSpecKeys.TensorShape].AsInt32Array();
            tensors.Add(ObservationKey.TensorOrImage(tensor[ObservationSpecKeys.TensorName].AsString(), shape,
                                                     tensor[ObservationSpecKeys.TensorIsImage].AsBool()));
            tensorSize += Product(shape);
        }
        string[] names = spec[ObservationSpecKeys.Names].AsStringArray();
        int vectorSize = size - tensorSize;
        return new ObservationSpec(vectorSize, names.Length == vectorSize ? names : null, tensors);
    }

    /// <summary><paramref name="spec"/> in the same form, for the editor's GDScript.</summary>
    public static Godot.Collections.Dictionary Write(ObservationSpec spec)
    {
        var tensors = new Godot.Collections.Array();
        foreach (var input in spec.Inputs)
            if (input != ObservationKey.Vector)
                tensors.Add(new Godot.Collections.Dictionary
                {
                    [ObservationSpecKeys.TensorName] = input.Name,
                    [ObservationSpecKeys.TensorShape] = spec.ShapeOf(input).ToArray(),
                    [ObservationSpecKeys.TensorIsImage] = input.IsImage,
                });
        return new Godot.Collections.Dictionary
        {
            [ObservationSpecKeys.Size] = spec.TotalSize,
            [ObservationSpecKeys.Names] = spec.Names.ToArray(),
            [ObservationSpecKeys.Tensors] = tensors,
        };
    }

    static int Product(int[] shape)
    {
        int product = 1;
        foreach (int d in shape) product *= d;
        return product;
    }
}
