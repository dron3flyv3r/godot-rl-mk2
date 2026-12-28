using System.Collections.Generic;

namespace GodotRL.Tools.BuiltIn;

/// <summary>Gathers an <see cref="ObservedNumber"/> from what the network saw, in two goes over the steps: first how far the values reach, then how they are spread.</summary>
sealed class NumberTally(int place, string name, GameRange? range, bool knowsRange)
{
    const int Bins = 40;

    /// <summary>More different values than a flag, a direction or a small count has.</summary>
    const int FewValues = 10;

    /// <summary>What the network sees at the ends of a range.</summary>
    const float LowEnd = -1f, HighEnd = 1f;

    readonly HashSet<float> _different = [];
    float _lowest = float.NaN, _highest = float.NaN;
    int _steps, _notFinite, _atLow, _atHigh;
    HistogramBins? _bins;

    public void Reach(float seen)
    {
        _steps++;
        if (!float.IsFinite(seen))
        {
            _notFinite++;
            return;
        }
        if (!(seen >= _lowest)) _lowest = seen;
        if (!(seen <= _highest)) _highest = seen;
        if (seen == LowEnd) _atLow++;
        if (seen == HighEnd) _atHigh++;
        if (_different.Count <= FewValues) _different.Add(seen);
    }

    public void Spread(float seen) => (_bins ??= BinsForAll()).Add(InGame(seen));

    public ObservedNumber ToObserved(bool? isScaledByModel)
    {
        bool hasEnds = range is not null || (!knowsRange && _lowest >= LowEnd && _highest <= HighEnd);
        return new ObservedNumber(place, name, ValueNaming.ObservationOf(name))
        {
            Steps = _steps,
            NotFinite = _notFinite,
            NeverChanged = _lowest == _highest,
            IsScaledByModel = isScaledByModel,
            Range = range,
            KnowsRange = knowsRange,
            Lowest = InGame(_lowest),
            Highest = InGame(_highest),
            AtLow = hasEnds ? _atLow : 0,
            AtHigh = hasEnds ? _atHigh : 0,
            HasFewValues = _different.Count <= FewValues,
            Spread = (_bins ??= BinsForAll()).ToHistogram(),
        };
    }

    float InGame(float seen) => range is { } r ? r.ToGame(seen) : seen;

    /// <summary>Over the whole range; without one, from the lowest to the highest value.</summary>
    HistogramBins BinsForAll()
    {
        if (range is { } r) return new HistogramBins(r.Low, r.High, Bins);
        if (_lowest < _highest) return new HistogramBins(_lowest, _highest, Bins);
        double middle = float.IsFinite(_lowest) ? _lowest : 0, margin = middle == 0 ? 0.5 : System.Math.Abs(middle) / 2;
        return new HistogramBins(middle - margin, middle + margin, Bins);
    }
}
