using System;
using GodotRL.Tensors;

namespace GodotRL.Devices;

/// <summary>
/// Convolution and max pool on the CPU: straight from the images, split over threads by image, the same bits for any
/// thread count. The forward pass is the inference kernel's code, so training and inference agree bit for bit.
/// </summary>
public sealed partial class CpuDevice : IFusedConv
{
    public Tensor Conv2D(Tensor x, Tensor weight, Tensor? bias, ConvGeometry geometry)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        int batch = BatchOf(x, geometry.InputSize);
        var o = Tensor.NewStorage(this, batch * geometry.OutputSize);
        ConvForward.Batch(A(StorageOf(x)), A(StorageOf(weight)), bias is null ? null : A(StorageOf(bias)), A(o), geometry, batch);
        return Tensor.Wrap(o, stackalloc int[] { batch, geometry.OutHeight, geometry.OutWidth, geometry.Filters });
    }

    public Tensor Conv2DInputGrad(Tensor grad, Tensor weight, ConvGeometry geometry)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        int batch = BatchOf(grad, geometry.OutputSize);
        var dx = Tensor.NewStorage(this, batch * geometry.InputSize);
        ConvInputGradient.AddBatch(A(StorageOf(grad)), A(StorageOf(weight)), A(dx), geometry, batch);
        return Tensor.Wrap(dx, stackalloc int[] { batch, geometry.InHeight, geometry.InWidth, geometry.Channels });
    }

    public Tensor Conv2DWeightGrad(Tensor x, Tensor grad, ConvGeometry geometry)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        int batch = BatchOf(x, geometry.InputSize);
        var dw = Tensor.NewStorage(this, geometry.PatchSize * geometry.Filters);
        ConvWeightGradient.AddBatch(A(StorageOf(x)), A(StorageOf(grad)), A(dw), geometry, batch);
        return Tensor.Wrap(dw, stackalloc int[] { geometry.KernelHeight, geometry.KernelWidth, geometry.Channels, geometry.Filters });
    }

    public (Tensor Output, Tensor Positions) MaxPool2D(Tensor x, ConvGeometry geometry)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        int batch = BatchOf(x, geometry.InputSize), size = batch * geometry.OutputSize;
        var o = Tensor.NewStorage(this, size);
        var positions = Tensor.NewStorage(this, size);
        PoolKernels.Forward(A(StorageOf(x)), A(o), A(positions), geometry, batch);
        return (Tensor.Wrap(o, stackalloc int[] { batch, geometry.OutHeight, geometry.OutWidth, geometry.Channels }),
                Tensor.Wrap(positions, stackalloc int[] { size }));
    }

    public Tensor MaxPool2DGrad(Tensor grad, Tensor positions, ConvGeometry geometry)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        int batch = BatchOf(grad, geometry.OutputSize);
        var dx = Tensor.NewStorage(this, batch * geometry.InputSize);
        PoolKernels.AddBackward(A(StorageOf(grad)), A(StorageOf(positions)), A(dx), geometry, batch);
        return Tensor.Wrap(dx, stackalloc int[] { batch, geometry.InHeight, geometry.InWidth, geometry.Channels });
    }

    static int BatchOf(Tensor t, int perRow)
    {
        ArgumentNullException.ThrowIfNull(t);
        return perRow == 0 ? 0 : t.Size / perRow;
    }
}
