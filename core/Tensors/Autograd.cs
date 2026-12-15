using System;
using System.Collections.Generic;

namespace GodotRL.Tensors;

/// <summary>Per-thread switch for gradient recording, and the backward pass.</summary>
public static class Autograd
{
    [ThreadStatic] static int _noGradDepth;
    [ThreadStatic] static BackwardScratch? _scratch;

    /// <summary>True when ops record gradients on this thread.</summary>
    public static bool Enabled => _noGradDepth == 0;

    /// <summary>Stops recording until the returned scope is disposed. Nests; allocates nothing.</summary>
    public static NoGradScope NoGrad()
    {
        _noGradDepth++;
        return new NoGradScope(true);
    }

    public readonly struct NoGradScope : IDisposable
    {
        readonly bool _active;
        internal NoGradScope(bool active) => _active = active;
        public void Dispose()
        {
            if (_active) _noGradDepth--;
        }
    }

    /// <summary>
    /// Walks the graph below <paramref name="root"/> in reverse topological order (an explicit stack, no recursion),
    /// asks each op's backward rule for its inputs' gradients and adds them to the leaves.
    /// </summary>
    internal static void RunBackward(Tensor root, Tensor gradient)
    {
        var scratch = _scratch is { InUse: false } cached ? cached : new BackwardScratch();
        _scratch = scratch;
        scratch.InUse = true;
        try
        {
            using var noGrad = NoGrad();
            var order = scratch.TopologicalOrder(root);
            var pending = scratch.Pending;
            pending[root] = gradient;
            for (int i = order.Count - 1; i >= 0; i--)
            {
                var t = order[i];
                if (!pending.Remove(t, out var g)) continue;
                if (t.GradFn is not { } node)
                {
                    t.AccumulateGrad(g);
                    continue;
                }
                var inputs = node.Inputs;
                var grads = scratch.Grads(inputs.Length);
                node.Record.Kind.Backward!(new BackwardContext(inputs, t, g, node.Record.Args, node.Saved), grads);
                for (int j = 0; j < inputs.Length; j++)
                {
                    var input = inputs[j];
                    var gi = grads[j];
                    if (gi is null || !input.RequiresGrad) continue;
                    if (!gi.Shape.SequenceEqual(input.Shape))
                        throw new InvalidOperationException(
                            $"The backward rule of {node.Record.Kind.Label} gave input {j} a gradient of shape {ShapeUtil.Format(gi.Shape)}; " +
                            $"the input is {ShapeUtil.Format(input.Shape)}.");
                    pending[input] = pending.TryGetValue(input, out var existing) ? existing + gi : gi;
                }
            }
        }
        finally
        {
            scratch.Clear();
            scratch.InUse = false;
        }
    }

    /// <summary>The backward pass's working collections, kept per thread so a warmed-up pass allocates none.</summary>
    sealed class BackwardScratch
    {
        readonly List<Tensor> _order = new();
        readonly HashSet<Tensor> _visited = new(ReferenceEqualityComparer.Instance);
        readonly Stack<(Tensor Node, bool Expanded)> _stack = new();
        Tensor?[] _grads = new Tensor?[4];

        public bool InUse;
        public Dictionary<Tensor, Tensor> Pending { get; } = new(ReferenceEqualityComparer.Instance);

        public List<Tensor> TopologicalOrder(Tensor root)
        {
            _stack.Push((root, false));
            while (_stack.Count > 0)
            {
                var (node, expanded) = _stack.Pop();
                if (expanded)
                {
                    _order.Add(node);
                    continue;
                }
                if (!_visited.Add(node)) continue;
                _stack.Push((node, true));
                if (node.GradFn is null) continue;
                foreach (var input in node.GradFn.Inputs)
                    if (input.RequiresGrad && !_visited.Contains(input))
                        _stack.Push((input, false));
            }
            return _order;
        }

        public Span<Tensor?> Grads(int count)
        {
            if (_grads.Length < count) _grads = new Tensor?[count];
            var span = _grads.AsSpan(0, count);
            span.Clear();
            return span;
        }

        public void Clear()
        {
            _order.Clear();
            _visited.Clear();
            _stack.Clear();
            Pending.Clear();
            Array.Clear(_grads);
        }
    }
}

/// <summary>A recorded op: what made a tensor, from which inputs, and what the forward pass kept for the backward rule.</summary>
internal sealed class GradNode(OpRecord record, Tensor[] inputs, Tensor? saved)
{
    public OpRecord Record { get; } = record;
    public Tensor[] Inputs { get; } = inputs;
    public Tensor? Saved { get; } = saved;
}
