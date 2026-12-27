using System;
using System.Collections.Generic;
using System.Linq;
using GodotRL.Observations;

namespace GodotRL.Tools.BuiltIn;

/// <summary>How much each number, and each picture as a whole, mattered over the sampled steps of a recording: added up as the steps are explained, so none has to be kept.</summary>
sealed class RecordingTally(IReadOnlyList<RecordedStep> sampled, int numbers, IReadOnlyList<ObservationKey> pictures)
{
    readonly HashSet<RecordedStep> _missing = [.. sampled];
    readonly double[] _numbers = new double[numbers], _pictures = new double[pictures.Count];

    public IReadOnlyList<RecordedStep> Sampled => sampled;
    public IReadOnlyList<ObservationKey> Pictures => pictures;
    public bool IsWhole => _missing.Count == 0;

    public bool Has(RecordedStep step) => !_missing.Contains(step);

    /// <summary>A step that is not sampled, or was counted before, changes nothing.</summary>
    public void Count(RecordedStep step, ReadOnlySpan<float> ofNumbers, ReadOnlySpan<double> ofPictures)
    {
        if (!_missing.Remove(step)) return;
        for (int i = 0; i < _numbers.Length; i++) _numbers[i] += Math.Abs(ofNumbers[i]);
        for (int i = 0; i < _pictures.Length; i++) _pictures[i] += ofPictures[i];
    }

    /// <summary>The part of each number, then of each picture, in all that decided the action: they add up to 1, or are all 0.</summary>
    public (float[] Numbers, float[] Pictures) Shares()
    {
        float[] shares = MeanAttribution.SharesOf([.. _numbers.Concat(_pictures).Select(sum => (float)(sum / sampled.Count))]);
        return (shares[.._numbers.Length], shares[_numbers.Length..]);
    }
}
