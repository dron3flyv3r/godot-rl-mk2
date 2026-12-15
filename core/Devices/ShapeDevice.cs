using System;
using GodotRL.Tensors;

namespace GodotRL.Devices;

/// <summary>Storage of the <see cref="ShapeDevice"/>: a length, no values.</summary>
internal sealed class ShapeStorage(Device device, int length) : Storage(device, length);

/// <summary>Allocates and computes nothing: finds output shapes, parameter shapes and state sizes by running modules.</summary>
internal sealed class ShapeDevice : Device
{
    public static ShapeDevice Instance { get; } = new();

    ShapeDevice() { }

    public override DeviceInfo Info => new("shape", "analysis", 0);

    protected internal override Storage Allocate(int length) => new ShapeStorage(this, length);
    protected internal override void Upload(ReadOnlySpan<float> source, Storage destination) { }
    protected internal override void Download(Storage source, Span<float> destination) => destination.Clear();
    protected internal override void Fill(Storage destination, float value) { }
    protected internal override void Copy(Storage source, Storage destination) { }
    protected internal override void Map(OpKind op, Storage x, Storage o, in OpArgs args) { }
    protected internal override void Binary(OpKind op, Storage a, ReadOnlySpan<int> aShape, Storage b, ReadOnlySpan<int> bShape,
                                            Storage o, ReadOnlySpan<int> oShape) { }
    protected internal override void Broadcast(Storage x, ReadOnlySpan<int> xShape, Storage o, ReadOnlySpan<int> outShape) { }
    protected internal override void SumAll(Storage x, Storage o) { }
    protected internal override void SumAxis(Storage x, int outer, int n, int inner, Storage o) { }
    protected internal override void MaxAxis(Storage x, int outer, int n, int inner, Storage o, Storage arg) { }
    protected internal override void MaxAxisBackward(Storage g, Storage arg, int outer, int n, int inner, Storage o) { }
    protected internal override double SumSquares(Storage x, double total) => total;
    protected internal override void LogSoftmax(Storage x, int rows, int cols, Storage o) { }
    protected internal override void LogSoftmaxBackward(Storage g, Storage y, int rows, int cols, Storage o) { }
    protected internal override void ReduceToShape(Storage g, ReadOnlySpan<int> gShape, Storage o, ReadOnlySpan<int> outShape) { }
    protected internal override void MatMul(Storage a, Storage b, Storage c, int m, int k, int n, bool transposeA, bool transposeB) { }
    protected internal override void Transpose(Storage x, int rows, int cols, Storage o) { }
    protected internal override void CopyBlock(Storage source, Storage destination, int rows, int count, int sourceStride,
                                               int sourceOffset, int destinationStride, int destinationOffset, bool accumulate) { }
    protected internal override void Gather(Storage x, ReadOnlySpan<int> indices, int cols, Storage o) { }
    protected internal override void GatherBackward(Storage g, ReadOnlySpan<int> indices, int cols, Storage o) { }
    protected internal override bool TryRun(OpKind op, ReadOnlySpan<Storage> inputs, Storage output, in OpArgs args) => true;
}
