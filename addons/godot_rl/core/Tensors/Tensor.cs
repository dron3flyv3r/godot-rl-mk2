using System;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using GodotRL.Devices;
using GodotRL.Seeding;

namespace GodotRL.Tensors;

/// <summary>
/// A dense, contiguous, row-major float32 tensor on one device. Ops never change their inputs; only
/// leaves are written. Gradients are recorded per op through its <see cref="OpKind"/>.
/// </summary>
public sealed partial class Tensor
{
    int[] _shape;
    Storage _storage;
    TensorArena? _arena;
    int _generation;
    bool _requiresGrad;
    bool _writing;
    Storage? _gradSpare;

    Tensor(Storage storage, int[] shape)
    {
        if (storage.Length != ShapeUtil.Size(shape))
            throw new ArgumentException($"Storage length {storage.Length} does not match shape {ShapeUtil.Format(shape)}.");
        _storage = storage;
        _shape = shape;
        _arena = TensorArena.Current;
        if (_arena is not null) _generation = _arena.Generation;
    }

    /// <summary>Never scoped to an arena: gradients of leaves and optimizer state.</summary>
    Tensor(Storage storage, int[] shape, bool persistent)
    {
        _storage = storage;
        _shape = shape;
    }

    /// <summary>An empty object of one rank for an arena that reuses tensor objects (<see cref="TensorArena.ReusesTensors"/>).</summary>
    internal static Tensor ForReuse(int rank) => new(null!, new int[rank], persistent: true);

    /// <summary>
    /// A result on <paramref name="storage"/>: a reused object (its own copy of the shape) inside a scope of an arena
    /// that reuses tensors, else a new one that keeps <paramref name="shape"/> (shapes never change, so they are shared).
    /// </summary>
    static Tensor Make(Storage storage, int[] shape) =>
        TensorArena.Current is { ReusesTensors: true } arena ? arena.RentTensor(shape.Length).Reset(storage, shape, arena) : new(storage, shape);

    /// <summary><see cref="Make(Storage, int[])"/> for a shape computed on the stack: copied either way.</summary>
    static Tensor MakeCopy(Storage storage, ReadOnlySpan<int> shape) =>
        TensorArena.Current is { ReusesTensors: true } arena ? arena.RentTensor(shape.Length).Reset(storage, shape, arena) : new(storage, shape.ToArray());

    Tensor Reset(Storage storage, ReadOnlySpan<int> shape, TensorArena arena)
    {
        if (storage.Length != ShapeUtil.Size(shape))
            throw new ArgumentException($"Storage length {storage.Length} does not match shape {ShapeUtil.Format(shape)}.");
        shape.CopyTo(_shape);
        _storage = storage;
        _arena = arena;
        _generation = arena.Generation;
        _requiresGrad = false;
        _writing = false;
        _gradSpare = null;
        GradFn = null;
        Grad = null;
        return this;
    }

    internal static Tensor Persistent(Device device, ReadOnlySpan<int> shape) =>
        new(device.Allocate(ShapeUtil.Size(shape)), shape.ToArray(), persistent: true);

    /// <summary>Zeroed storage for a result: from the thread's arena inside a scope, else newly allocated.</summary>
    internal static Storage NewStorage(Device device, int size) =>
        TensorArena.Current is { } arena ? arena.Rent(device, size) : device.Allocate(size);

    internal static Tensor Wrap(Storage storage, int[] shape) => Make(storage, shape);
    internal static Tensor Wrap(Storage storage, ReadOnlySpan<int> shape) => MakeCopy(storage, shape);

    internal Storage Storage
    {
        get
        {
            if (_arena is not null && _arena.Generation != _generation) ThrowOutOfScope();
            return _storage;
        }
    }

    internal int[] ShapeArray => _shape;

    void ThrowOutOfScope() => throw new InvalidOperationException(
        $"This tensor {ShapeUtil.Format(_shape)} was made inside a TensorArena scope that has ended; its memory is reused. " +
        "Copy what you need (Item(), ToArray()) before the scope ends.");

    // Creation (on Device.Current unless a device is given)
    public static Tensor Zeros(params ReadOnlySpan<int> shape) => Zeros(Device.Current, shape);
    public static Tensor Zeros(Device device, params ReadOnlySpan<int> shape) => MakeCopy(NewStorage(device, ShapeUtil.Size(shape)), shape);

    public static Tensor Full(float value, params ReadOnlySpan<int> shape)
    {
        var t = Zeros(shape);
        t.Device.Fill(t._storage, value);
        return t;
    }

    public static Tensor Scalar(float value) => Full(value);

    /// <summary>Copies <paramref name="values"/>.</summary>
    public static Tensor From(ReadOnlySpan<float> values, params ReadOnlySpan<int> shape) => From(Device.Current, values, shape);

    public static Tensor From(Device device, ReadOnlySpan<float> values, params ReadOnlySpan<int> shape)
    {
        if (values.Length != ShapeUtil.Size(shape))
            throw new ArgumentException($"{values.Length} values do not fill shape {ShapeUtil.Format(shape)}.");
        var t = Zeros(device, shape);
        t.Write(values);
        return t;
    }

    /// <summary>Standard normal samples drawn on the host, so every device gets the same values.</summary>
    public static Tensor Randn(Rng rng, params ReadOnlySpan<int> shape)
    {
        var t = Zeros(shape);
        using var w = t.OpenWrite();
        foreach (ref float v in w.Values) v = rng.NextGaussian();
        return t;
    }

    /// <summary>Uniform samples in [low, high), drawn on the host.</summary>
    public static Tensor Uniform(Rng rng, float low, float high, params ReadOnlySpan<int> shape)
    {
        var t = Zeros(shape);
        using var w = t.OpenWrite();
        foreach (ref float v in w.Values) v = low + (high - low) * rng.NextFloat();
        return t;
    }

    // Shape and identity
    public ReadOnlySpan<int> Shape => _shape;
    public int Rank => _shape.Length;
    public int Size => _storage.Length;
    /// <summary>The size of one axis; negative axes count from the end.</summary>
    public int SizeOf(int axis) => _shape[ShapeUtil.NormalizeAxis(axis, Rank)];
    public Device Device => _storage.Device;

    // Autograd
    internal GradNode? GradFn { get; private set; }

    /// <summary>Settable on leaves only.</summary>
    public bool RequiresGrad
    {
        get => _requiresGrad;
        set
        {
            if (!IsLeaf) throw new InvalidOperationException("RequiresGrad can only be set on a leaf tensor; Detach() gives one.");
            _requiresGrad = value;
        }
    }

    /// <summary>The accumulated gradient of a leaf after <see cref="Backward"/>; null until then and after <see cref="ZeroGrad"/>.</summary>
    public Tensor? Grad { get; private set; }

    public bool IsLeaf => GradFn is null;

    /// <summary>The op that made this tensor; null for leaves.</summary>
    public OpRecord? Op => GradFn?.Record;

    /// <summary>
    /// Implicit gradient 1 only for a size-1 tensor. Gradients accumulate across calls. A leaf's gradient owns its
    /// storage and reuses it after <see cref="ZeroGrad"/>, so a kept old <see cref="Grad"/> tensor changes too.
    /// </summary>
    public void Backward(Tensor? gradient = null)
    {
        if (!_requiresGrad)
            throw new InvalidOperationException("Backward() on a tensor that does not require gradients: did any input have RequiresGrad set, with gradients recorded?");
        if (gradient is null)
        {
            if (Size != 1) throw new InvalidOperationException($"Backward() without a gradient needs a one-element tensor; the shape is {ShapeUtil.Format(_shape)}.");
            gradient = Wrap(NewStorage(Device, 1), _shape);
            Device.Fill(gradient._storage, 1f);
        }
        else
        {
            if (!gradient.Shape.SequenceEqual(_shape))
                throw new ArgumentException($"The gradient's shape {ShapeUtil.Format(gradient._shape)} is not the tensor's {ShapeUtil.Format(_shape)}.");
            SameDevice(this, gradient, "Backward");
        }
        Autograd.RunBackward(this, gradient);
    }

    internal void AccumulateGrad(Tensor g)
    {
        var device = Device;
        if (Grad is null)
        {
            var storage = _gradSpare is { } spare && spare.Length == Size && ReferenceEquals(spare.Device, device) ? spare : device.Allocate(Size);
            device.Copy(g.Storage, storage);
            _gradSpare = storage;
            Grad = new Tensor(storage, _shape, persistent: true);
        }
        else
        {
            var grad = Grad._storage;
            device.Binary(Ops.Add, grad, _shape, g.Storage, _shape, grad, _shape);
        }
    }

    public void ZeroGrad() => Grad = null;

    /// <summary>A leaf sharing this tensor's values, not connected to any graph.</summary>
    public Tensor Detach() => Make(Storage, _shape);

    // Reading and writing (writes on leaves only)
    /// <summary>The values, row-major: on the CPU the tensor's own memory, elsewhere a host copy.</summary>
    public ReadOnlySpan<float> Read()
    {
        var storage = Storage;
        if (storage.Device.TryGetHostSpan(storage, out var span)) return span;
        var host = TensorArena.Current is { } arena ? arena.RentHost(storage.Length) : new float[storage.Length];
        storage.Device.Download(storage, host);
        return host;
    }

    public void CopyTo(Span<float> destination)
    {
        if (destination.Length < Size) throw new ArgumentException($"CopyTo: {destination.Length} values cannot hold {Size}.");
        var storage = Storage;
        if (storage.Device.TryGetHostSpan(storage, out var span)) span.CopyTo(destination);
        else storage.Device.Download(storage, destination[..Size]);
    }

    public float[] ToArray()
    {
        var result = new float[Size];
        CopyTo(result);
        return result;
    }

    /// <summary>The value of a one-element tensor (a loss).</summary>
    public float Item()
    {
        if (Size != 1) throw new InvalidOperationException($"Item() needs exactly one element; the shape is {ShapeUtil.Format(_shape)}.");
        return Read()[0];
    }

    [IndexerName("At")]
    public float this[params ReadOnlySpan<int> index] => Read()[Offset(index)];

    int Offset(ReadOnlySpan<int> index)
    {
        if (index.Length != Rank) throw new ArgumentException($"{Rank} indices are needed for shape {ShapeUtil.Format(_shape)}, not {index.Length}.");
        int offset = 0;
        for (int d = 0; d < index.Length; d++)
        {
            if ((uint)index[d] >= (uint)_shape[d])
                throw new IndexOutOfRangeException($"Index {index[d]} is out of range for axis {d} of shape {ShapeUtil.Format(_shape)}.");
            offset = offset * _shape[d] + index[d];
        }
        return offset;
    }

    public void Write(ReadOnlySpan<float> values)
    {
        if (values.Length != Size) throw new ArgumentException($"Write: {values.Length} values for a tensor of {Size} ({ShapeUtil.Format(_shape)}).");
        using var w = OpenWrite();
        values.CopyTo(w.Values);
    }

    /// <summary>Overwrites this leaf with <paramref name="source"/>'s values on the device; nothing is recorded.</summary>
    public void CopyFrom(Tensor source)
    {
        ArgumentNullException.ThrowIfNull(source);
        RequireWritable();
        if (!source.Shape.SequenceEqual(_shape))
            throw new ArgumentException($"CopyFrom: the source is {ShapeUtil.Format(source._shape)}, this tensor {ShapeUtil.Format(_shape)}.");
        var device = SameDevice(this, source, "CopyFrom");
        Storage target = Storage, from = source.Storage;
        if (!ReferenceEquals(target, from)) device.Copy(from, target);
    }

    /// <summary>A writable view of a leaf's values; on a non-host device it downloads first and uploads on dispose.</summary>
    public TensorWriter OpenWrite()
    {
        RequireWritable();
        var storage = Storage;
        _writing = true;
        if (storage.Device.TryGetHostSpan(storage, out var span)) return new TensorWriter(this, span, null);
        var host = TensorArena.Current is { } arena ? arena.RentHost(storage.Length) : new float[storage.Length];
        storage.Device.Download(storage, host);
        return new TensorWriter(this, host, host);
    }

    void RequireWritable()
    {
        if (!IsLeaf)
            throw new InvalidOperationException($"This tensor {ShapeUtil.Format(_shape)} was made by {GradFn!.Record.Kind.Label}; writing into it " +
                                                "would give wrong gradients. Write into a leaf (Detach() gives one).");
        if (_writing) throw new InvalidOperationException("This tensor is already open for writing.");
    }

    internal void EndWrite(float[]? host)
    {
        _writing = false;
        if (host is not null) _storage.Device.Upload(host, _storage);
    }

    /// <summary>A new leaf with copied values on the same device.</summary>
    public Tensor Copy()
    {
        var storage = Storage;
        var copy = NewStorage(storage.Device, Size);
        storage.Device.Copy(storage, copy);
        return Make(copy, _shape);
    }

    // Devices
    /// <summary>A recorded copy on <paramref name="device"/>: gradients flow back.</summary>
    public Tensor To(Device device)
    {
        ArgumentNullException.ThrowIfNull(device);
        var source = Storage;
        if (ReferenceEquals(source.Device, device)) return this;
        var target = NewStorage(device, Size);
        Transfer(source, target);
        return Result(target, _shape, Ops.ToDevice, default, this);
    }

    /// <summary>Moves this tensor object (and its gradient) in place; parameters stay referenced by optimizers.</summary>
    public void MoveTo(Device device)
    {
        ArgumentNullException.ThrowIfNull(device);
        if (!IsLeaf) throw new InvalidOperationException("Only leaf tensors (parameters) move in place.");
        var source = Storage;
        if (ReferenceEquals(source.Device, device)) return;
        var target = device.Allocate(Size);
        Transfer(source, target);
        _storage = target;
        _gradSpare = null;
        if (Grad is not null)
        {
            var grad = device.Allocate(Size);
            Transfer(Grad._storage, grad);
            Grad = new Tensor(grad, _shape, persistent: true);
            _gradSpare = grad;
        }
    }

    static void Transfer(Storage source, Storage target)
    {
        if (source.Device.TryGetHostSpan(source, out var from)) target.Device.Upload(from, target);
        else if (target.Device.TryGetHostSpan(target, out var to)) source.Device.Download(source, to);
        else
        {
            var host = TensorArena.Current is { } arena ? arena.RentHost(source.Length) : new float[source.Length];
            source.Device.Download(source, host);
            target.Device.Upload(host, target);
        }
    }

    /// <summary>The device both tensors are on; throws when they differ (no hidden copies).</summary>
    internal static Device SameDevice(Tensor a, Tensor b, string what)
    {
        var device = a._storage.Device;
        if (!ReferenceEquals(device, b._storage.Device))
            throw new InvalidOperationException($"{what}: the tensors are on {device} and {b._storage.Device}. Move one with To(device) first.");
        return device;
    }

    // Recording
    internal static Tensor Result(Storage storage, int[] shape, OpKind op, in OpArgs args, Tensor input) =>
        ResultKeeping(storage, shape, op, args, input, null);

    /// <summary>A one-input result whose backward rule reads <paramref name="saved"/> (max positions).</summary>
    internal static Tensor ResultKeeping(Storage storage, int[] shape, OpKind op, in OpArgs args, Tensor input, Tensor? saved) =>
        RecordedOne(Make(storage, shape), op, args, input, saved);

    /// <summary><see cref="Result(Storage, int[], OpKind, in OpArgs, Tensor)"/> for a shape computed on the stack.</summary>
    internal static Tensor ResultOf(Storage storage, ReadOnlySpan<int> shape, OpKind op, in OpArgs args, Tensor input) =>
        RecordedOne(MakeCopy(storage, shape), op, args, input, null);

    internal static Tensor ResultKeepingOf(Storage storage, ReadOnlySpan<int> shape, OpKind op, in OpArgs args, Tensor input, Tensor saved) =>
        RecordedOne(MakeCopy(storage, shape), op, args, input, saved);

    static Tensor RecordedOne(Tensor t, OpKind op, in OpArgs args, Tensor input, Tensor? saved)
    {
        if (Records(op) && input._requiresGrad) t.Record(op, args, [input], saved);
        return t;
    }

    internal static Tensor Result(Storage storage, int[] shape, OpKind op, in OpArgs args, Tensor a, Tensor b) =>
        RecordedPair(Make(storage, shape), op, args, a, b);

    internal static Tensor PairResultOf(Storage storage, ReadOnlySpan<int> shape, OpKind op, in OpArgs args, Tensor a, Tensor b) =>
        RecordedPair(MakeCopy(storage, shape), op, args, a, b);

    static Tensor RecordedPair(Tensor t, OpKind op, in OpArgs args, Tensor a, Tensor b)
    {
        if (Records(op) && (a._requiresGrad || b._requiresGrad)) t.Record(op, args, [a, b], null);
        return t;
    }

    internal static Tensor Result(Storage storage, int[] shape, OpKind op, in OpArgs args, ReadOnlySpan<Tensor> inputs, Tensor? saved = null) =>
        RecordedMany(Make(storage, shape), op, args, inputs, saved);

    internal static Tensor ManyResultOf(Storage storage, ReadOnlySpan<int> shape, OpKind op, in OpArgs args, ReadOnlySpan<Tensor> inputs) =>
        RecordedMany(MakeCopy(storage, shape), op, args, inputs, null);

    static Tensor RecordedMany(Tensor t, OpKind op, in OpArgs args, ReadOnlySpan<Tensor> inputs, Tensor? saved)
    {
        if (!Records(op)) return t;
        foreach (var input in inputs)
            if (input._requiresGrad)
            {
                t.Record(op, args, inputs.ToArray(), saved);
                break;
            }
        return t;
    }

    static bool Records(OpKind op) => Autograd.Enabled && op.Backward is not null;

    void Record(OpKind op, in OpArgs args, Tensor[] inputs, Tensor? saved)
    {
        _requiresGrad = true;
        GradFn = new GradNode(new OpRecord(op, args), inputs, saved);
    }

    public override string ToString()
    {
        const int maxValues = 8;
        var sb = new StringBuilder("Tensor(");
        sb.Append(ShapeUtil.Format(_shape)).Append(", [");
        bool inScope = _arena is null || _arena.Generation == _generation;
        if (inScope)
        {
            var values = ReadForDisplay();
            for (int i = 0; i < Math.Min(values.Length, maxValues); i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append(values[i].ToString("G5", CultureInfo.InvariantCulture));
            }
            if (Size > maxValues) sb.Append(", ...");
        }
        else sb.Append("out of scope");
        sb.Append(']');
        if (_storage.Device is not CpuDevice) sb.Append(", device=").Append(_storage.Device);
        if (_requiresGrad) sb.Append(GradFn is null ? ", requires_grad" : $", grad_fn={GradFn.Record.Kind.Label}");
        return sb.Append(')').ToString();
    }

    ReadOnlySpan<float> ReadForDisplay()
    {
        if (_storage.Device.TryGetHostSpan(_storage, out var span)) return span;
        var host = new float[_storage.Length];
        _storage.Device.Download(_storage, host);
        return host;
    }
}

/// <summary>A writable span over a leaf tensor; disposing it publishes the values to the device.</summary>
public ref struct TensorWriter
{
    readonly Tensor? _tensor;
    readonly float[]? _host;
    bool _done;

    internal TensorWriter(Tensor tensor, Span<float> values, float[]? host)
    {
        _tensor = tensor;
        Values = values;
        _host = host;
        _done = false;
    }

    public Span<float> Values { get; }

    public void Dispose()
    {
        if (_done || _tensor is null) return;
        _done = true;
        _tensor.EndWrite(_host);
    }
}
