using System;
using GodotRL.Tensors;

namespace GodotRL.Devices;

/// <summary>
/// Convolution and max pool on the CPU. The forward pass convolves directly (no scratch), in the order the inference
/// kernel uses, so training and inference agree bit for bit; the gradients unfold windows (im2col) and multiply.
/// </summary>
public sealed partial class CpuDevice : IFusedConv
{
    public Tensor Conv2D(Tensor x, Tensor weight, Tensor? bias, ConvGeometry geometry)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        int batch = BatchOf(x, geometry.InputSize);
        var o = Tensor.NewStorage(this, batch * geometry.OutputSize);
        ConvKernels.Direct(A(StorageOf(x)), A(StorageOf(weight)), bias is null ? default : A(StorageOf(bias)), A(o), geometry, batch);
        return Tensor.Wrap(o, stackalloc int[] { batch, geometry.OutHeight, geometry.OutWidth, geometry.Filters });
    }

    public Tensor Conv2DInputGrad(Tensor grad, Tensor weight, ConvGeometry geometry)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        int batch = BatchOf(grad, geometry.OutputSize), windows = batch * geometry.OutHeight * geometry.OutWidth;
        var columns = A(Scratch(windows * geometry.PatchSize));
        Kernels.MatMulTransB(A(StorageOf(grad)), A(StorageOf(weight)), columns, windows, geometry.Filters, geometry.PatchSize);
        var dx = Tensor.NewStorage(this, batch * geometry.InputSize);
        ConvKernels.Col2Im(columns, A(dx), geometry, batch);
        return Tensor.Wrap(dx, stackalloc int[] { batch, geometry.InHeight, geometry.InWidth, geometry.Channels });
    }

    public Tensor Conv2DWeightGrad(Tensor x, Tensor grad, ConvGeometry geometry)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        int batch = BatchOf(x, geometry.InputSize), windows = batch * geometry.OutHeight * geometry.OutWidth;
        var columns = A(Scratch(windows * geometry.PatchSize));
        ConvKernels.Im2Col(A(StorageOf(x)), columns, geometry, batch);
        var dw = Tensor.NewStorage(this, geometry.PatchSize * geometry.Filters);
        Kernels.MatMulTransA(columns, A(StorageOf(grad)), A(dw), geometry.PatchSize, windows, geometry.Filters);
        return Tensor.Wrap(dw, stackalloc int[] { geometry.KernelHeight, geometry.KernelWidth, geometry.Channels, geometry.Filters });
    }

    public (Tensor Output, Tensor Positions) MaxPool2D(Tensor x, ConvGeometry geometry)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        int batch = BatchOf(x, geometry.InputSize), size = batch * geometry.OutputSize;
        var o = Tensor.NewStorage(this, size);
        var positions = Tensor.NewStorage(this, size);
        ConvKernels.MaxPool(A(StorageOf(x)), A(o), A(positions), geometry, batch);
        return (Tensor.Wrap(o, stackalloc int[] { batch, geometry.OutHeight, geometry.OutWidth, geometry.Channels }),
                Tensor.Wrap(positions, stackalloc int[] { size }));
    }

    public Tensor MaxPool2DGrad(Tensor grad, Tensor positions, ConvGeometry geometry)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        int batch = BatchOf(grad, geometry.OutputSize);
        var dx = Tensor.NewStorage(this, batch * geometry.InputSize);
        ConvKernels.MaxPoolBackward(A(StorageOf(grad)), A(StorageOf(positions)), A(dx), geometry, batch);
        return Tensor.Wrap(dx, stackalloc int[] { batch, geometry.InHeight, geometry.InWidth, geometry.Channels });
    }

    static int BatchOf(Tensor t, int perRow)
    {
        ArgumentNullException.ThrowIfNull(t);
        return perRow == 0 ? 0 : t.Size / perRow;
    }
}
