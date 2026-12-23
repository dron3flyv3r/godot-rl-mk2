using System;
using GodotRL.Tensors;

namespace GodotRL.Algorithms.Teams;

/// <summary>
/// Multi-head attention among the members of each row's set: queries, keys and values are [rows, members, units] and the
/// mask [rows, members] is 1 where a member is there. One that is not gives nothing, gets zeros and has no gradient. It runs
/// in training only, so it has no inference kernel.
/// </summary>
[Op("masked_attention", Label = "Masked attention")]
public sealed class MaskedAttention(int heads) : TensorFunction
{
    public Tensor Of(Tensor queries, Tensor keys, Tensor values, Tensor mask) => Apply(queries, keys, values, mask);

    protected override Tensor Forward(FunctionContext ctx, ReadOnlySpan<Tensor> inputs)
    {
        ArgumentNullException.ThrowIfNull(ctx);
        var at = new Layout(inputs[0], heads);
        var q = ctx.Read(inputs[0]);
        var k = ctx.Read(inputs[1]);
        var v = ctx.Read(inputs[2]);
        var mask = ctx.Read(inputs[3]);
        var output = ctx.Output(at.Rows, at.Members, at.Units);
        var weights = ctx.Output(at.Rows, heads, at.Members, at.Members);
        using (var into = output.OpenWrite())
        using (var attends = weights.OpenWrite())
            for (int row = 0; row < at.Rows; row++)
                for (int head = 0; head < heads; head++)
                    for (int i = 0; i < at.Members; i++)
                    {
                        if (mask[row * at.Members + i] == 0f) continue;
                        var share = attends.Values.Slice(at.Weight(row, head, i), at.Members);
                        Shares(q.Slice(at.Part(row, i, head), at.Width), k, mask.Slice(row * at.Members, at.Members), at, row, head, share);
                        var sum = into.Values.Slice(at.Part(row, i, head), at.Width);
                        for (int j = 0; j < at.Members; j++) AddScaled(sum, v.Slice(at.Part(row, j, head), at.Width), share[j]);
                    }
        ctx.Save(inputs[0], inputs[1], inputs[2], inputs[3], weights);
        return output;
    }

    protected override void Backward(FunctionContext ctx, Tensor grad, Span<Tensor?> inputGrads)
    {
        ArgumentNullException.ThrowIfNull(ctx);
        var at = new Layout(ctx.Saved(0), heads);
        var q = ctx.Read(ctx.Saved(0));
        var k = ctx.Read(ctx.Saved(1));
        var v = ctx.Read(ctx.Saved(2));
        var mask = ctx.Read(ctx.Saved(3));
        var weights = ctx.Read(ctx.Saved(4));
        var g = ctx.Read(grad);
        inputGrads[0] = ctx.Output(at.Rows, at.Members, at.Units);
        inputGrads[1] = ctx.Output(at.Rows, at.Members, at.Units);
        inputGrads[2] = ctx.Output(at.Rows, at.Members, at.Units);
        using var queries = inputGrads[0]!.OpenWrite();
        using var keys = inputGrads[1]!.OpenWrite();
        using var values = inputGrads[2]!.OpenWrite();
        var pull = new float[at.Members];
        for (int row = 0; row < at.Rows; row++)
            for (int head = 0; head < heads; head++)
                for (int i = 0; i < at.Members; i++)
                {
                    if (mask[row * at.Members + i] == 0f) continue;
                    var share = weights.Slice(at.Weight(row, head, i), at.Members);
                    var error = g.Slice(at.Part(row, i, head), at.Width);
                    float mean = 0f;
                    for (int j = 0; j < at.Members; j++)
                    {
                        pull[j] = Dot(error, v.Slice(at.Part(row, j, head), at.Width));
                        mean += share[j] * pull[j];
                    }
                    for (int j = 0; j < at.Members; j++)
                    {
                        if (share[j] == 0f) continue;
                        float score = share[j] * (pull[j] - mean) * at.Scale;
                        AddScaled(values.Values.Slice(at.Part(row, j, head), at.Width), error, share[j]);
                        AddScaled(queries.Values.Slice(at.Part(row, i, head), at.Width), k.Slice(at.Part(row, j, head), at.Width), score);
                        AddScaled(keys.Values.Slice(at.Part(row, j, head), at.Width), q.Slice(at.Part(row, i, head), at.Width), score);
                    }
                }
    }

    /// <summary>How much one member looks at each other: a softmax over the members that are there.</summary>
    static void Shares(ReadOnlySpan<float> query, ReadOnlySpan<float> keys, ReadOnlySpan<float> mask, in Layout at, int row, int head, Span<float> into)
    {
        float highest = float.NegativeInfinity, sum = 0f;
        for (int j = 0; j < into.Length; j++)
        {
            if (mask[j] == 0f) continue;
            into[j] = Dot(query, keys.Slice(at.Part(row, j, head), at.Width)) * at.Scale;
            highest = MathF.Max(highest, into[j]);
        }
        for (int j = 0; j < into.Length; j++)
        {
            if (mask[j] == 0f) continue;
            into[j] = MathF.Exp(into[j] - highest);
            sum += into[j];
        }
        for (int j = 0; j < into.Length; j++) into[j] /= sum;
    }

    static float Dot(ReadOnlySpan<float> a, ReadOnlySpan<float> b)
    {
        float sum = 0f;
        for (int i = 0; i < a.Length; i++) sum += a[i] * b[i];
        return sum;
    }

    static void AddScaled(Span<float> into, ReadOnlySpan<float> values, float scale)
    {
        for (int i = 0; i < into.Length; i++) into[i] += values[i] * scale;
    }

    /// <summary>Where a head's part of a member lies.</summary>
    readonly struct Layout
    {
        readonly int _heads;

        public Layout(Tensor queries, int heads)
        {
            (Rows, Members, Units) = (queries.SizeOf(0), queries.SizeOf(1), queries.SizeOf(2));
            if (Units % heads != 0) throw new ArgumentException($"{Units} units cannot be shared by {heads} heads.");
            _heads = heads;
            Width = Units / heads;
            Scale = 1f / MathF.Sqrt(Width);
        }

        public int Rows { get; }
        public int Members { get; }
        public int Units { get; }
        public int Width { get; }
        public float Scale { get; }

        public int Part(int row, int member, int head) => (row * Members + member) * Units + head * Width;
        public int Weight(int row, int head, int member) => ((row * _heads + head) * Members + member) * Members;
    }
}
