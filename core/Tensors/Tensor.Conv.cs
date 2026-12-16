using System;
using GodotRL.Devices;

namespace GodotRL.Tensors;

public sealed partial class Tensor
{
    /// <summary>
    /// Convolves each row (one <c>[H, W, C]</c> grid, channels last, in any shape that holds exactly its values) with
    /// <paramref name="weight"/> (<c>[kh, kw, C, F]</c> values, in any shape) and adds <paramref name="bias"/>
    /// (<c>[F]</c>, or null): <c>[B, OH, OW, F]</c>. Runs natively on an <see cref="IFusedConv"/> device, otherwise as
    /// window rows times the weight matrix.
    /// </summary>
    public Tensor Conv2D(Tensor weight, Tensor? bias, ConvGeometry geometry)
    {
        ArgumentNullException.ThrowIfNull(weight);
        ArgumentNullException.ThrowIfNull(geometry);
        int batch = RowsOf(geometry, "Conv2D");
        if (weight.Size != geometry.PatchSize * geometry.Filters)
            throw new ArgumentException($"Conv2D: the weight {ShapeUtil.Format(weight.Shape)} must hold {geometry.KernelHeight}×" +
                                        $"{geometry.KernelWidth}×{geometry.Channels}×{geometry.Filters} values.", nameof(weight));
        if (bias is not null && bias.Size != geometry.Filters)
            throw new ArgumentException($"Conv2D: the bias {ShapeUtil.Format(bias.Shape)} must hold {geometry.Filters} values.", nameof(bias));
        var device = SameDevice(this, weight, "Conv2D");
        if (bias is not null) SameDevice(this, bias, "Conv2D");
        if (device is not IFusedConv fused) return ConvComposite(weight, bias, geometry, batch);
        var y = fused.Conv2D(this, weight, bias, geometry);
        return bias is null
            ? Result(y.Storage, y._shape, Ops.Conv2D, OpArgs.Of(geometry), this, weight)
            : Result(y.Storage, y._shape, Ops.Conv2D, OpArgs.Of(geometry), [this, weight, bias]);
    }

    /// <summary>
    /// The maximum of each window of each row's <c>[H, W, C]</c> grid, per channel (valid padding; ties go to the first
    /// window cell): <c>[B, OH, OW, C]</c>.
    /// </summary>
    public Tensor MaxPool2D(ConvGeometry geometry)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        int batch = RowsOf(geometry, "MaxPool2D");
        if (Device is not IFusedConv fused)
            return Windows(geometry, batch).Reshape(-1, geometry.KernelHeight * geometry.KernelWidth, geometry.Channels).Max(1)
                .Reshape(batch, geometry.OutHeight, geometry.OutWidth, geometry.Channels);
        var (y, positions) = fused.MaxPool2D(this, geometry);
        return ResultKeeping(y.Storage, y._shape, Ops.MaxPool2D, OpArgs.Of(geometry), this, positions);
    }

    int RowsOf(ConvGeometry geometry, string op)
    {
        if (Rank < 2 || Size != _shape[0] * geometry.InputSize)
            throw new ArgumentException($"{op}: each row of {ShapeUtil.Format(_shape)} must hold a {geometry.InHeight}×{geometry.InWidth}×" +
                                        $"{geometry.Channels} grid ({geometry.InputSize} values).");
        return _shape[0];
    }

    Tensor ConvComposite(Tensor weight, Tensor? bias, ConvGeometry geometry, int batch)
    {
        var y = Windows(geometry, batch).Reshape(-1, geometry.PatchSize).MatMul(weight.Reshape(geometry.PatchSize, geometry.Filters));
        if (bias is not null) y += bias.Reshape(geometry.Filters);
        return y.Reshape(batch, geometry.OutHeight, geometry.OutWidth, geometry.Filters);
    }

    /// <summary>
    /// Every window's cells as rows <c>[B · OH · OW · kh · kw, C]</c>, in (ky, kx) order; a padding cell reads a zero
    /// row appended after the input's cells.
    /// </summary>
    Tensor Windows(ConvGeometry geometry, int batch)
    {
        int cells = batch * geometry.InHeight * geometry.InWidth;
        var rows = geometry.Pads
            ? Concat([Reshape(1, Size), Zeros(Device, 1, geometry.Channels)]).Reshape(cells + 1, geometry.Channels)
            : Reshape(cells, geometry.Channels);
        return rows.TakeRows(geometry.WindowRows(batch));
    }
}
