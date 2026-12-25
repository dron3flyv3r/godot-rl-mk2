using System;
using GodotRL.Data;
using GodotRL.Diagnostics;
using GodotRL.Inference;
using GodotRL.Seeding;

namespace GodotRL.Models.Starting;

/// <summary>The action parameters a model gives on average, over random observations on the scale it was trained with.</summary>
internal static class TypicalParameters
{
    const int Rows = 256;

    public static float[] Of(ModelFile model)
    {
        var diagnostics = new DiagnosticList();
        var policy = Policy.From(model, diagnostics);
        diagnostics.ThrowIfErrors();
        int size = model.Header.Observations.TotalSize;
        var observations = new float[Rows * size];
        var rng = new Rng(1);
        foreach (ref float value in observations.AsSpan()) value = rng.NextGaussian();
        for (int row = 0; row < Rows; row++)
        {
            var observation = observations.AsSpan(row * size, size);
            ObservationNormalizer.ToRaw(model, observation);
            foreach (var image in model.Header.Observations.ImageRanges)
                foreach (ref float value in observation.Slice(image.Start, image.Count)) value = rng.NextFloat();
        }
        var parameters = new float[Rows * policy.Layout.ParameterSize];
        policy.Parameters(observations, Rows, parameters);
        var mean = new float[policy.Layout.ParameterSize];
        for (int i = 0; i < parameters.Length; i++) mean[i % mean.Length] += parameters[i] / Rows;
        return mean;
    }
}
