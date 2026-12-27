using System;
using System.Collections.Generic;

namespace GodotRL.Tools.BuiltIn;

/// <summary>What the page needs of one explained step.</summary>
/// <param name="Choice">The choice that was explained; null for values.</param>
sealed record KeptStep(float[] Values, int? Choice);

/// <summary>
/// The explained steps of everything the tool showed since it opened, up to a number of values in all. The oldest go first, but never one that is on
/// the page now: it would be worked out again at every click.
/// </summary>
sealed class StepStore(long mostValues)
{
    /// <summary>128 MB: about 2,000 pictures of 128 x 128 pixels, or 10,000 of 48 x 64.</summary>
    public const long UsualValues = 1L << 25;

    readonly Dictionary<(ExplainedSteps Of, RecordedStep Step), KeptStep> _known = [];
    readonly Queue<(ExplainedSteps Of, RecordedStep Step)> _oldest = [];
    HashSet<ExplainedSteps> _shown = [];
    HashSet<RecordedStep> _shownSteps = [];
    long _values;

    /// <summary>How many steps fit when each takes this many values.</summary>
    public int MostSteps(long valuesPerStep) => (int)Math.Clamp(mostValues / Math.Max(1, valuesPerStep), 1, int.MaxValue);

    /// <summary>What is on the page from now on. No more steps than <see cref="MostSteps"/> allows.</summary>
    public void Show(IEnumerable<ExplainedSteps> shown, IEnumerable<RecordedStep> steps) => (_shown, _shownSteps) = ([.. shown], [.. steps]);

    public KeptStep? Known(ExplainedSteps of, RecordedStep step) => _known.GetValueOrDefault((of, step));

    /// <summary>Not kept when there is no room beside what is on the page, unless it is on the page too.</summary>
    public void Keep(ExplainedSteps of, RecordedStep step, KeptStep kept)
    {
        for (int left = _oldest.Count; left > 0 && !HasRoomFor(kept); left--) LookAtTheOldest();
        if (!HasRoomFor(kept) && !IsShown((of, step))) return;
        _known.Add((of, step), kept);
        _oldest.Enqueue((of, step));
        _values += kept.Values.Length;
    }

    bool HasRoomFor(KeptStep kept) => _values + kept.Values.Length <= mostValues;
    bool IsShown((ExplainedSteps Of, RecordedStep Step) one) => _shownSteps.Contains(one.Step) && _shown.Contains(one.Of);

    void LookAtTheOldest()
    {
        var oldest = _oldest.Dequeue();
        if (IsShown(oldest)) _oldest.Enqueue(oldest);
        else if (_known.Remove(oldest, out var gone)) _values -= gone.Values.Length;
    }
}
