using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace GodotRL.Tools;

/// <summary>What one input will be loaded from.</summary>
sealed record PlannedInput(ToolInputEntry Entry, IReadOnlyList<ToolCandidate> Offered, IReadOnlyList<ToolCandidate> Chosen, IReadOnlyList<string> Stamps);

/// <summary>A required input without a value, and why the user has none.</summary>
sealed record MissingInput(ToolInputEntry Entry, string Reason);

/// <summary>The files behind a set of inputs at one moment, before anything is loaded.</summary>
sealed class InputPlan
{
    readonly string _toolId;
    readonly ToolSubject _subject;

    InputPlan(string toolId, ToolSubject subject, IReadOnlyList<PlannedInput> inputs)
    {
        _toolId = toolId;
        _subject = subject;
        Inputs = inputs;
    }

    public IReadOnlyList<PlannedInput> Inputs { get; }

    /// <param name="choices">The chosen keys by input name; an input that is not in it gets the kind's best.</param>
    public static InputPlan Of(RLToolKind kind, ToolSubject subject, IReadOnlyDictionary<string, IReadOnlyList<string>> choices) =>
        new(kind.Id, subject, kind.Schema.Inputs.Select(entry => Plan(entry, subject, choices.GetValueOrDefault(entry.Name))).ToArray());

    /// <summary>The first required input that has no value; null when all have one.</summary>
    public MissingInput? Missing()
    {
        foreach (var (entry, offered, chosen, _) in Inputs)
            if (chosen.Count == 0 && !entry.IsOptional)
                return new(entry, offered.Count == 0 ? entry.Kind.NoneReason(_subject) : $"Choose at least one: {entry.Label}.");
        return null;
    }

    /// <summary>Whether a followed input would now load something else than <paramref name="loaded"/> did.</summary>
    public bool HasGrownSince(InputPlan? loaded) =>
        Inputs.Any(input => input.Entry.Follow) && (loaded is null || !Followed().SequenceEqual(loaded.Followed()));

    public async Task<IReadOnlyList<IReadOnlyList<LoadedInput>>> Load(CancellationToken cancellation)
    {
        var all = new List<IReadOnlyList<LoadedInput>>();
        foreach (var (entry, _, chosen, stamps) in Inputs)
        {
            var values = new List<LoadedInput>();
            try
            {
                foreach (var (candidate, stamp) in chosen.Zip(stamps))
                {
                    cancellation.ThrowIfCancellationRequested();
                    values.Add(await SharedInputs.Load(entry.Kind, candidate, stamp, _toolId, _subject, cancellation));
                }
            }
            catch (Exception e) when (!cancellation.IsCancellationRequested) { throw ToolFailure.WhileLoading(entry.Label, e); }
            all.Add(values);
        }
        return all;
    }

    IEnumerable<(string Name, string Key, string Stamp)> Followed() =>
        from input in Inputs
        where input.Entry.Follow
        from source in input.Chosen.Zip(input.Stamps)
        select (input.Entry.Name, source.First.Key, source.Second);

    static PlannedInput Plan(ToolInputEntry entry, ToolSubject subject, IReadOnlyList<string>? keys)
    {
        try
        {
            var offered = entry.Kind.Candidates(subject);
            var chosen = Choose(entry, offered, keys);
            return new(entry, offered, chosen, chosen.Select(candidate => entry.Kind.Stamp(candidate, subject)).ToArray());
        }
        catch (Exception e) { throw ToolFailure.WhileLoading(entry.Label, e); }
    }

    static IReadOnlyList<ToolCandidate> Choose(ToolInputEntry entry, IReadOnlyList<ToolCandidate> offered, IReadOnlyList<string>? keys)
    {
        var chosen = (keys ?? []).Distinct().Select(key => offered.FirstOrDefault(c => c.Key == key)).OfType<ToolCandidate>().ToArray();
        bool choseNone = keys is { Count: 0 } && (entry.IsList || entry.IsOptional);
        if (chosen.Length == 0 && !choseNone) chosen = offered.ToArray();
        return entry.IsList ? chosen : chosen.Take(1).ToArray();
    }
}
