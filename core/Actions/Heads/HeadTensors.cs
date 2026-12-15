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

    /// <summary>Host-side values written into a new leaf tensor: samples and modes carry no gradient.</summary>
    public static Tensor Rows(float[] values, int rows, int width) => Tensor.From(values, rows, width);

    /// <summary>[rows] indices from the first column of stored discrete values.</summary>
    public static int[] Choices(Tensor values)
    {
        var read = values.Read();
        int rows = values.SizeOf(0);
        int width = rows == 0 ? 1 : values.Size / rows;
        var choices = new int[rows];
        for (int r = 0; r < rows; r++) choices[r] = (int)MathF.Round(read[r * width]);
        return choices;
    }
}
