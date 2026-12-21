using System;
using GodotRL.Tensors;

namespace GodotRL.Actions;

/// <summary>Shared tensor plumbing of the built-in heads' training distributions.</summary>
static class HeadTensors
{
    /// <summary>Per-row temperatures as a [rows, 1] column that broadcasts over a branch's values.</summary>
    public static Tensor? TemperatureColumn(in HeadInputs inputs, int rows)
    {
        if (inputs.Temperature is not { } temperature) return null;
        if (temperature.Size != rows)
            throw new ArgumentException($"The temperatures hold {temperature.Size} values for {rows} rows.");
        return temperature.Rank == 2 && temperature.SizeOf(1) == 1 ? temperature : temperature.Reshape(rows, 1);
    }
}
