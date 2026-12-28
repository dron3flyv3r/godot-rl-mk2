using System;
using System.Collections.Generic;
using System.Linq;

namespace GodotRL.Tools.BuiltIn;

/// <summary>How several values of one observation are named in a sentence.</summary>
public static class ObservedWords
{
    /// <summary>More names than this are counted.</summary>
    const int MostNames = 3;

    /// <summary>"velocity/0 and velocity/1"; "12 values of rays" when there are many.</summary>
    public static string Names(IReadOnlyList<Observed> found)
    {
        ArgumentNullException.ThrowIfNull(found);
        return found.Count <= MostNames ? NumberWords.List([.. found.Select(one => one.Name)]) : $"{found.Count} values of {found[0].Observation}";
    }

    /// <summary>The first form for one value, the second for several.</summary>
    public static string For(IReadOnlyList<Observed> found, string one, string several) => found.Count == 1 ? one : several;

    /// <summary>"67% and 62%"; the largest when there are many, or all are the same.</summary>
    internal static string Percents(IReadOnlyList<ObservedNumber> found, Func<ObservedNumber, float> share)
    {
        string[] all = [.. found.Select(one => NumberWords.PercentOf(share(one)))];
        return all.Distinct().Count() == 1 ? all[0] : all.Length <= MostNames ? NumberWords.List(all) : $"up to {NumberWords.PercentOf(found.Max(share))}";
    }

    internal static string Of(GameRange range) => $"{NumberWords.Of(range.Low)} to {NumberWords.Of(range.High)}";

    /// <summary>Whether small or large numbers do harm depends on whether the model brings them to one scale.</summary>
    internal static string AboutScale(bool? isScaledByModel, string otherwise) => isScaledByModel switch
    {
        true => "This model scales its inputs itself, so it learns all the same.",
        false => otherwise,
        null => "That does no harm to a model that scales its inputs itself, as most do.",
    };

    internal static ObservationLevel LevelByScale(bool? isScaledByModel) => isScaledByModel == false ? ObservationLevel.Warning : ObservationLevel.Note;
}
