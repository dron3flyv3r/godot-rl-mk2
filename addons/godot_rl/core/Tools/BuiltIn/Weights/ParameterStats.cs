using System;
using System.Globalization;
using System.Linq;

namespace GodotRL.Tools.BuiltIn;

/// <summary>A parameter in a few numbers. NaN and infinite values are counted, and left out of the others.</summary>
/// <param name="Spread">The standard deviation.</param>
/// <param name="Largest">The value farthest from zero, without its sign.</param>
/// <param name="NearZero">The share, from 0 to 1.</param>
/// <param name="DeadUnits">Units whose every weight is near zero: whatever comes in, they give the same.</param>
sealed record ParameterStats(ParameterValues Parameter, float Mean, float Spread, float Largest, float NearZero, int NotFinite, int DeadUnits)
{
    public string NearZeroText => NearZero.ToString("0.#%", CultureInfo.InvariantCulture);

    public static ParameterStats Of(ParameterValues parameter, float nearZero)
    {
        double sum = 0, squares = 0;
        float largest = 0;
        int finite = 0, near = 0;
        foreach (float value in parameter.Values)
        {
            if (!float.IsFinite(value)) continue;
            finite++;
            sum += value;
            squares += (double)value * value;
            largest = Math.Max(largest, Math.Abs(value));
            if (Math.Abs(value) < nearZero) near++;
        }
        double mean = finite == 0 ? 0 : sum / finite;
        double variance = finite == 0 ? 0 : Math.Max(0, squares / finite - mean * mean);
        return new ParameterStats(parameter, (float)mean, (float)Math.Sqrt(variance), largest, finite == 0 ? 0 : (float)near / finite,
            parameter.Values.Count - finite, DeadUnitsIn(parameter, nearZero));
    }

    /// <summary>Only for weights that units multiply their inputs with; a bias or a scale of zero is no sign of anything.</summary>
    static int DeadUnitsIn(ParameterValues parameter, float nearZero)
    {
        if (parameter.IsOffset || parameter.Shape.Count < 2) return 0;
        var alive = new bool[parameter.Units];
        for (int i = 0; i < parameter.Values.Count; i++)
            if (!(Math.Abs(parameter.Values[i]) < nearZero)) alive[i % alive.Length] = true;
        return alive.Count(isAlive => !isAlive);
    }
}
