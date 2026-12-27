using System;
using System.Collections.Generic;
using System.Linq;
using GodotRL.NN.Layers;
using GodotRL.Observations;
using GodotRL.Tensors;

namespace GodotRL.Tools;

/// <summary>Which part of a picture one cell of a convolution's answer looks at, through every convolution, pool and activation in between.</summary>
public sealed class ReceptiveField
{
    readonly IReadOnlyList<ConvGeometry> _windows;

    ReceptiveField(ObservationKey input, IReadOnlyList<ConvGeometry> windows) => (Input, _windows) = (input, windows);

    /// <summary>The picture it looks at.</summary>
    public ObservationKey Input { get; }

    /// <summary>Null when the layer does not look at patches of one picture: it is no convolution, or several inputs meet before it.</summary>
    public static ReceptiveField? Of(ModelNetwork model, LayerRef layer)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(layer);
        var graph = model.Header.Graph;
        var windows = new List<ConvGeometry>();
        string? at = layer.Id;
        while (at is not null && graph.FindNode(at) is { } node)
        {
            if (model.ModuleOf(node.Id) is IWindowLayer window) windows.Add(window.Geometry);
            else if (!node.Layer.KeepsUnits) return null;
            at = GraphPaths.SourceOf(graph, node);
        }
        var input = graph.Inputs.FirstOrDefault(input => input.Id == at);
        var key = input is null ? null : model.Header.Observations.Inputs.FirstOrDefault(key => key.Name == input.Name);
        return key is not null && windows.Count > 0 && ObservationKinds.IsPicture(key) ? new ReceptiveField(key, windows) : null;
    }

    /// <summary>The patch behind the cell at this row and column of the answer, cut at the picture's edges.</summary>
    public PicturePatch At(int row, int column)
    {
        (int top, int bottom, int left, int right) = (row, row, column, column);
        foreach (var window in _windows)
        {
            (top, bottom) = Read(top, bottom, window.StrideHeight, window.KernelHeight, window.PadTop, window.InHeight);
            (left, right) = Read(left, right, window.StrideWidth, window.KernelWidth, window.PadLeft, window.InWidth);
        }
        return new PicturePatch(top, left, bottom - top + 1, right - left + 1);
    }

    /// <summary>The cells before a window layer that cells <paramref name="first"/> to <paramref name="last"/> after it read.</summary>
    static (int First, int Last) Read(int first, int last, int stride, int kernel, int padding, int size) =>
        (Math.Max(0, first * stride - padding), Math.Min(size - 1, last * stride - padding + kernel - 1));
}
