using System;
using System.Collections.Generic;
using System.Linq;
using GodotRL.Actions;
using GodotRL.Tensors;

namespace GodotRL.Tools;

/// <summary>
/// The number an explanation is about: how much better a choice scores than the choices do on average, or a value of a continuous action in
/// agent units. An action of several values has no one number, so there the change is a length: how far the action as a whole moves.
/// How a head's parameters become scores or values is the head's own (<see cref="ActionHeadKind.Readout"/>), so an extension's heads work too.
/// </summary>
public sealed class ExplainedOutput
{
    ExplainedOutput(ModelNetwork model, ActionRef action, int? choice) => (Model, Action, Choice) = (model, action, choice);

    /// <summary>
    /// An action of the model. <paramref name="choice"/> is the choice to explain, or the one value of a continuous action; without it each step's own
    /// choice (<see cref="At"/>), or all the values together.
    /// </summary>
    public static ExplainedOutput Of(ModelNetwork model, ActionRef action, int? choice = null)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(action);
        if (action.Index < 0 || action.Index >= model.Header.Actions.Layout.Slots.Length)
            throw new ArgumentException($"The model has no action number {action.Index}.", nameof(action));
        var output = new ExplainedOutput(model, action, choice);
        if (choice < 0 || choice >= output.Size) throw new ArgumentOutOfRangeException(nameof(choice), choice, $"'{action.Label}' has 0 to {output.Size - 1}.");
        return output;
    }

    public ModelNetwork Model { get; }
    public ActionRef Action { get; }
    public int? Choice { get; }

    /// <summary>True when the action picks one of several choices, false when it is one or more values.</summary>
    public bool IsChoice => Slot.Head.Preview == HeadPreview.Probabilities;

    /// <summary>The choices, or the values.</summary>
    public int Size => IsChoice ? Slot.PreviewSize : Slot.ValueSize;

    BranchSlot Slot => Model.Header.Actions.Layout.Slots[Action.Index];

    /// <summary>The score of every choice, or every value in agent units: [rows, <see cref="Size"/>], with gradients. From <see cref="NetworkPass.Parameters"/>.</summary>
    public Tensor Values(Tensor parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        return Slot.Head.Readout(parameters.SliceLast(Slot.Params, Slot.ParamSize), Slot);
    }

    /// <summary>How likely every choice is, [rows, <see cref="Size"/>] row by row. Only for a choice.</summary>
    /// <param name="masks">What the agent was allowed to do in each row (<see cref="Recording.Masks"/>): a forbidden choice has 0. Null when all is allowed.</param>
    public float[] Probabilities(Tensor parameters, Tensor? masks = null)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        if (!IsChoice) throw new InvalidOperationException($"'{Action.Label}' has values, no choices.");
        using var noGrad = Autograd.NoGrad();
        var distribution = Slot.Head.Build(parameters.SliceLast(Slot.Params, Slot.ParamSize), Slot, new HeadInputs(masks, null));
        var rows = new float[parameters.SizeOf(0) * Size];
        for (int row = 0; row < parameters.SizeOf(0); row++) distribution.WritePreview(row, rows.AsSpan(row * Size, Size));
        return rows;
    }

    /// <summary>Which choices one row of <see cref="Recording.Masks"/> allows; all of them without one, or when the row forbids every choice.</summary>
    public IReadOnlyList<bool> Allowed(Tensor? mask)
    {
        var allowed = Enumerable.Repeat(true, Size).ToArray();
        if (mask is null || Slot.MaskSize != Size) return allowed;
        var row = mask.Read().Slice(Slot.Mask, Size);
        for (int choice = 0; choice < Size; choice++) allowed[choice] = row[choice] != 0f;
        return allowed.Contains(true) ? allowed : [.. allowed.Select(_ => true)];
    }

    /// <summary>
    /// This output with the choice of one step: the one the agent took when the recording is of this model, else the one of those allowed there that the model likes best.
    /// Itself when the choice is set or there is none to make.
    /// </summary>
    public ExplainedOutput At(RecordedStep step, Recording recording, Tensor? memory = null)
    {
        ArgumentNullException.ThrowIfNull(step);
        ArgumentNullException.ThrowIfNull(recording);
        if (!IsChoice || Choice is not null) return this;
        return new ExplainedOutput(Model, Action, (recording.IsOf(Model) ? TakenAt(step) : null) ?? BestAt(recording.Rows([step]), recording.Masks([step]), memory));
    }

    /// <summary>The choice whose value in agent units the recording has; null when none gives it.</summary>
    int? TakenAt(RecordedStep step)
    {
        var slot = Slot;
        if (slot.ValueSize != 1) return null;
        Span<float> agent = stackalloc float[1];
        for (int choice = 0; choice < Size; choice++)
        {
            slot.Head.ToAgent(slot, [choice], agent);
            if (agent[0] == step.Action[slot.Value]) return choice;
        }
        return null;
    }

    int BestAt(Tensor observation, Tensor? mask, Tensor? memory)
    {
        using var noGrad = Autograd.NoGrad();
        var allowed = Allowed(mask);
        float[] scores = Values(Model.Pass(observation, memory).Parameters).ToArray();
        return Best([.. scores.Select((score, choice) => allowed[choice] ? score : float.NegativeInfinity)]);
    }

    /// <summary>
    /// The one number of each row: the choice's score minus the mean score (without a <see cref="Choice"/>, of the row's best), the value, or for several
    /// values together the length of the action.
    /// </summary>
    public float[] Numbers(Tensor values)
    {
        var rows = Checked(values);
        return Rows(values, row => IsLength ? MathF.Sqrt(rows.Of(row).Sum(v => v * v)) : Weighted(rows.Of(row), WeightsOf(rows.Of(row))));
    }

    /// <summary>
    /// How much the output changes from one row to another, both from <see cref="Values"/>: more when it is higher in <paramref name="to"/>. For several
    /// values together it is the length of the change, never below 0. Without a <see cref="Choice"/> it is about the best one in <paramref name="to"/>. Either side may be a single row for all of the other's.
    /// </summary>
    public float[] Changes(Tensor from, Tensor to)
    {
        var (before, after) = (Checked(from), Checked(to));
        return Rows(from.SizeOf(0) == 1 ? to : from, row => Weighted(Difference(before.Of(row), after.Of(row)), DirectionOf(before.Of(row), after.Of(row))));
    }

    /// <summary>
    /// The factor of each value in <see cref="Changes"/>, so a method that takes gradients knows of what: the sum of factor times change is the change.
    /// [rows, <see cref="Size"/>].
    /// </summary>
    public Tensor Direction(Tensor from, Tensor to)
    {
        var (before, after) = (Checked(from), Checked(to));
        int rows = Math.Max(before.Count, after.Count);
        return Tensor.From(Enumerable.Range(0, rows).SelectMany(row => DirectionOf(before.Of(row), after.Of(row))).ToArray(), rows, Size);
    }

    /// <summary>
    /// How much the whole action changes, whatever the choice: the length of the change of its values, or for a choice the share of the probability
    /// that goes elsewhere (0 to 1). Between rows of <see cref="NetworkPass.Parameters"/>.
    /// </summary>
    /// <param name="masks">As for <see cref="Probabilities"/>: what was forbidden in a row takes no part in its change.</param>
    public float[] ActionChanges(Tensor from, Tensor to, Tensor? masks = null)
    {
        ArgumentNullException.ThrowIfNull(from);
        ArgumentNullException.ThrowIfNull(to);
        if (from.SizeOf(0) != to.SizeOf(0)) throw new ArgumentException($"{from.SizeOf(0)} rows before and {to.SizeOf(0)} after.");
        float[] before = IsChoice ? Probabilities(from, masks) : Values(from).ToArray(), after = IsChoice ? Probabilities(to, masks) : Values(to).ToArray();
        return Rows(from, row =>
        {
            var difference = Difference(before.AsSpan(row * Size, Size).ToArray(), after.AsSpan(row * Size, Size).ToArray());
            return IsChoice ? difference.Sum(MathF.Abs) / 2f : Length(difference);
        });
    }

    bool IsLength => !IsChoice && Choice is null && Size > 1;

    float[] DirectionOf(float[] from, float[] to)
    {
        if (!IsLength) return WeightsOf(to);
        var difference = Difference(from, to);
        float length = Length(difference);
        return length == 0f ? new float[Size] : Array.ConvertAll(difference, d => d / length);
    }

    /// <summary>A choice against the mean of all, or one value.</summary>
    float[] WeightsOf(float[] row)
    {
        var weights = new float[Size];
        if (IsChoice) Array.Fill(weights, -1f / Size);
        weights[Choice ?? (IsChoice ? Best(row) : 0)] += 1f;
        return weights;
    }

    static int Best(ReadOnlySpan<float> scores)
    {
        int best = 0;
        for (int i = 1; i < scores.Length; i++)
            if (scores[i] > scores[best]) best = i;
        return best;
    }

    static float Length(float[] values) => MathF.Sqrt(values.Sum(v => v * v));
    static float Weighted(float[] values, float[] weights) => values.Zip(weights, (v, w) => v * w).Sum();
    static float[] Difference(float[] from, float[] to) => [.. to.Zip(from, (t, f) => t - f)];
    static float[] Rows(Tensor like, Func<int, float> number) => [.. Enumerable.Range(0, like.SizeOf(0)).Select(number)];

    ValueRows Checked(Tensor values)
    {
        ArgumentNullException.ThrowIfNull(values);
        return values.Rank == 2 && values.SizeOf(1) == Size ? new ValueRows(values.ToArray(), values.SizeOf(0), Size)
            : throw new ArgumentException($"'{Action.Label}' has rows of {Size} values; got the shape {ShapeUtil.Format(values.Shape)}. Give what Values(parameters) returned.");
    }

    readonly record struct ValueRows(float[] Values, int Count, int Size)
    {
        /// <summary>The row, or the only one there is.</summary>
        public float[] Of(int row) => Values.AsSpan((Count == 1 ? 0 : row) * Size, Size).ToArray();
    }
}
