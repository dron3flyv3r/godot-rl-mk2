using System;
using GodotRL.Tensors;

namespace GodotRL.Devices;

/// <summary>
/// The built-in device: SIMD kernels on the host, fused Adam. Partial: a built-in fused family (conv, LSTM) adds
/// its capability interface in a new file.
/// </summary>
public sealed partial class CpuDevice : Device, IFusedAdam
{
    public static CpuDevice Instance { get; } = new();

    CpuDevice() { }

    public override DeviceInfo Info => throw new NotImplementedException();

    protected internal override Storage Allocate(int length) => throw new NotImplementedException();
    protected internal override void Upload(ReadOnlySpan<float> source, Storage destination) => throw new NotImplementedException();
    protected internal override void Download(Storage source, Span<float> destination) => throw new NotImplementedException();
    protected internal override void Fill(Storage destination, float value) => throw new NotImplementedException();
    protected internal override void Copy(Storage source, Storage destination) => throw new NotImplementedException();
    protected internal override void Map(OpKind op, Storage x, Storage o, in OpArgs args) => throw new NotImplementedException();
    protected internal override void Binary(OpKind op, Storage a, ReadOnlySpan<int> aShape, Storage b, ReadOnlySpan<int> bShape,
                                            Storage o, ReadOnlySpan<int> oShape) => throw new NotImplementedException();
    protected internal override void Broadcast(Storage x, ReadOnlySpan<int> xShape, Storage o, ReadOnlySpan<int> outShape) => throw new NotImplementedException();
    protected internal override void SumAll(Storage x, Storage o) => throw new NotImplementedException();
    protected internal override void SumAxis(Storage x, int outer, int n, int inner, Storage o) => throw new NotImplementedException();
    protected internal override void MaxAxis(Storage x, int outer, int n, int inner, Storage o, Storage arg) => throw new NotImplementedException();
    protected internal override void MaxAxisBackward(Storage g, Storage arg, int outer, int n, int inner, Storage o) => throw new NotImplementedException();
    protected internal override double SumSquares(Storage x, double total) => throw new NotImplementedException();
    protected internal override void LogSoftmax(Storage x, int rows, int cols, Storage o) => throw new NotImplementedException();
    protected internal override void LogSoftmaxBackward(Storage g, Storage y, int rows, int cols, Storage o) => throw new NotImplementedException();
    protected internal override void MatMul(Storage a, Storage b, Storage c, int m, int k, int n, bool transposeA, bool transposeB) => throw new NotImplementedException();
    protected internal override void Transpose(Storage x, int rows, int cols, Storage o) => throw new NotImplementedException();
    protected internal override void CopyBlock(Storage source, Storage destination, int rows, int count,
                                               int sourceStride, int sourceOffset, int destinationStride, int destinationOffset) => throw new NotImplementedException();
    protected internal override void Gather(Storage x, ReadOnlySpan<int> indices, int cols, Storage o) => throw new NotImplementedException();
    protected internal override void GatherBackward(Storage g, ReadOnlySpan<int> indices, int cols, Storage o) => throw new NotImplementedException();

    public void AdamStep(Tensor parameter, Tensor grad, Tensor m, Tensor v, in AdamStepArgs args) => throw new NotImplementedException();
}
