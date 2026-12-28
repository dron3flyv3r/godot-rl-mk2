using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace GodotRL.Tools;

/// <summary>One of the things the tool's inputs have (a layer, an action, a metric), stored by a stable key.</summary>
public abstract class ChoiceOptionKind<T> : ToolOptionKind<T> where T : class
{
    public sealed override ToolOptionControl Control => ToolOptionControl.Choice;

    /// <summary>What the inputs offer now, the best choice first.</summary>
    protected abstract IEnumerable<T> Choices(ToolOptionContext context);
    protected abstract string KeyOf(T value);
    protected abstract string LabelOf(T value);

    /// <summary>For a kind whose labels say what tells the choices apart: one for each of them.</summary>
    protected virtual IReadOnlyList<string> LabelsOf(IReadOnlyList<T> choices) => [.. choices.Select(LabelOf)];

    /// <summary>A choice of an earlier page that no input offers yet but that is still a good one, or null.</summary>
    protected virtual T? Known(string key) => null;

    /// <summary>Choices with one label (a reward and a game metric both named Coin) show their keys too.</summary>
    public sealed override IReadOnlyList<ToolCandidate> Candidates(ToolOptionContext context)
    {
        var choices = Choices(context).ToArray();
        var labels = LabelsOf(choices);
        var shared = labels.GroupBy(label => label).Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
        return [.. choices.Zip(labels, (c, label) => new ToolCandidate(KeyOf(c), shared.Contains(label) ? $"{label} ({KeyOf(c)})" : label))];
    }

    public sealed override JsonElement Write(T value) => OptionJson.Of(KeyOf(value));

    public sealed override bool TryRead(JsonElement json, ToolOptionContext context, out T? value)
    {
        value = null;
        if (json.ValueKind != JsonValueKind.String || json.GetString() is not { } key) return false;
        value = Choices(context).FirstOrDefault(c => KeyOf(c) == key) ?? Known(key);
        return value is not null;
    }
}
