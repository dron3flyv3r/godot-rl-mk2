using System;
using System.Collections.Generic;
using System.Linq;
using GodotRL.Observations;
using GodotRL.Tensors;

namespace GodotRL.Tools;

/// <summary>
/// Integrated gradients (Sundararajan and others, 2017): follows the output from the baseline to the observation and gives every value its part of the change.
/// Over all inputs the parts add up to that change; more points are taken until they do within <see cref="Tolerance"/>, or <see cref="MostPoints"/> is reached.
/// </summary>
public sealed class IntegratedGradients : AttributionMethod
{
    const int FirstPoints = 32;

    /// <summary>For values whose parts cancel out: this much of all parts together is always near enough.</summary>
    const float ToleranceOfParts = 0.001f;

    public override string Id => "integrated_gradients";
    public override string Label => "Integrated gradients";

    /// <summary>How far the sum may be from the change, as a part of it.</summary>
    public float Tolerance { get; init; } = 0.01f;

    /// <summary>The most points on the way from the baseline to the observation.</summary>
    public int MostPoints { get; init; } = 512;

    public override bool Fits(ObservationKey input) => true;
    public override int? RankFor(ObservationKey input) => ObservationKinds.IsPicture(input) ? 1 : 0;

    public override float[] Explain(AttributionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return ExplainEach(request, [request.Input])[0];
    }

    /// <summary>One way from the baseline to the observation gives the parts of every input.</summary>
    public override IReadOnlyList<float[]> ExplainEach(AttributionRequest request, IReadOnlyList<ObservationKey> inputs)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(inputs);
        var path = new Path(request);
        float[] parts;
        for (int points = Math.Min(FirstPoints, Math.Max(1, MostPoints)); ; points = Math.Min(2 * points, MostPoints))
        {
            parts = path.Parts(points);
            float missing = MathF.Abs(parts.Sum() - path.Change);
            if (points >= MostPoints || missing <= Tolerance * MathF.Abs(path.Change) + ToleranceOfParts * parts.Sum(MathF.Abs)) break;
        }
        request.Progress?.Invoke(1);
        return [.. inputs.Select(input => request.For(input).Range).Select(range => parts.AsSpan(range.Start, range.Count).ToArray())];
    }

    /// <summary>The straight line from the baseline to the observation.</summary>
    sealed class Path
    {
        readonly AttributionRequest _request;
        readonly TensorArena _arena = new();
        readonly float[] _from, _way, _direction;
        Tensor? _points;

        public Path(AttributionRequest request)
        {
            _request = request;
            _from = request.Baseline.ToArray();
            _way = [.. request.Observation.ToArray().Zip(_from, (to, from) => to - from)];
            using var noGrad = Autograd.NoGrad();
            Tensor before = request.Run(request.Baseline), after = request.Run(request.Observation);
            Change = request.Output.Changes(before, after)[0];
            _direction = request.Output.Direction(before, after).ToArray();
        }

        /// <summary>What the output gained on the way.</summary>
        public float Change { get; }

        /// <summary>The mean gradient at the middles of <paramref name="points"/> equal pieces, times the way each value went.</summary>
        public float[] Parts(int points)
        {
            var sum = new double[_way.Length];
            for (int done = 0; done < points;)
            {
                int rows = Math.Min(_request.MostRows, points - done);
                AddGradients(done, rows, points, sum);
                done += rows;
            }
            return [.. sum.Zip(_way, (gradient, way) => (float)(gradient / points * way))];
        }

        /// <summary>Kept outside the arena from one batch to the next, because its gradient is.</summary>
        Tensor PointsOf(int rows)
        {
            if (_points?.SizeOf(0) != rows)
            {
                _points = Tensor.Zeros(rows, _way.Length);
                _points.RequiresGrad = true;
            }
            _points.ZeroGrad();
            return _points;
        }

        void AddGradients(int first, int rows, int points, double[] sum)
        {
            int size = _way.Length;
            var at = PointsOf(rows);
            using var scope = _arena.Begin();
            using (var write = at.OpenWrite())
                for (int r = 0; r < rows; r++)
                {
                    float t = (first + r + 0.5f) / points;
                    var row = write.Values.Slice(r * size, size);
                    for (int i = 0; i < size; i++) row[i] = _from[i] + t * _way[i];
                }
            var values = _request.Run(at);
            if (!values.RequiresGrad) return;
            values.Backward(Tensor.From(_direction, 1, _direction.Length).BroadcastTo(rows, _direction.Length));
            var gradients = at.Grad!.Read();
            for (int r = 0; r < rows; r++)
                for (int i = 0; i < size; i++) sum[i] += gradients[r * size + i];
        }
    }
}
