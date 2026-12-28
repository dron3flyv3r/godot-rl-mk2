using System;
using System.Collections.Generic;
using Godot;
using GodotRL.Bridge;
using GodotRL.Diagnostics;
using GodotRL.Observations;

namespace GodotRL;

/// <summary>
/// What a C# sensor writes its observations into, in <c>Write(RLObservationWriter obs)</c>.
/// <para>Each value is scaled by its <see cref="ObservationKey{T}"/> as it is added; when the sensor returns, its values
/// cross to the agent's writer in one call, with their names on the first row only. After that row a write builds no key
/// names and reuses its buffers; what it allocates is the engine's own wrapper for the values it hands over (one
/// <see cref="Variant"/> per crossing: one for the values, one more for each tensor). While the agent's writer is
/// inspected (the Agent dock, the scene check), each value also crosses as given with the range it is read against.</para>
/// </summary>
public sealed class RLObservationWriter
{
    public static readonly DiagnosticCode WrongTensorSize = new("observation.tensor_size", Severity.Error,
        "A tensor observation got a different number of values than its key's shape holds.",
        "Write exactly as many values as the key's dimensions multiply to.");

    static readonly Vector2 NotScaled = new(float.NegativeInfinity, float.PositiveInfinity);

    readonly List<string> _names = [];
    /// <summary>For each named value, the range it was scaled from.</summary>
    readonly List<Vector2> _ranges = [];
    /// <summary>The key name of every write of the sensor's first row, which later rows must repeat.</summary>
    readonly List<string> _order = [];
    readonly Dictionary<ObservationKey, TensorBuffer> _tensors = [];
    readonly Variant[] _valuesCall = new Variant[1];
    readonly Variant[] _namedValuesCall = new Variant[2];
    readonly Variant[] _inspectedValuesCall = new Variant[5];
    readonly Variant[] _rangesCall = new Variant[1];
    readonly Variant[] _tensorCall = new Variant[4];
    readonly Variant[] _inspectedTensorCall = new Variant[5];
    float[] _values = new float[16];
    float[] _raw = new float[16], _low = new float[16], _high = new float[16];
    float[] _sent = [];
    string[] _sentNames = [];
    int _count;
    int _writes;
    bool _learnsOrder;
    bool _recording;
    bool _inspecting;
    GodotObject? _target;

    /// <summary>Writes one value of the key's type, in the form the key's value kind gives it: a number with a range is scaled to -1..1.</summary>
    public void Add<T>(ObservationKey<T> key, in T value) where T : unmanaged
    {
        FollowOrder(key.Name);
        int size = key.ObservedSize;
        if (_count + size > _values.Length) Array.Resize(ref _values, Math.Max(_values.Length * 2, _count + size));
        key.Observe(value, _values.AsSpan(_count, size));
        if (_inspecting)
        {
            if (_count + size > _raw.Length) GrowInspection(_count + size);
            key.Inspect(value, _raw.AsSpan(_count, size), _low.AsSpan(_count, size), _high.AsSpan(_count, size));
        }
        if (_recording) NoteLayout(key, size);
        _count += size;
    }

    void NoteLayout<T>(ObservationKey<T> key, int size) where T : unmanaged
    {
        ObservationValueNames.Append(_names, key.Name, size);
        var range = key.ScaledRange is { } scaled ? new Vector2(scaled.Low, scaled.High) : NotScaled;
        for (int i = 0; i < size; i++) _ranges.Add(range);
    }

    /// <summary>
    /// Writes a tensor input of its own, row by row, channels last. The values are clamped to -1..1 (an image's to 0..1), not
    /// scaled, and there must be as many as the key's shape holds.
    /// <para>It crosses at once; the row holds the tensors in name order.</para>
    /// </summary>
    public void AddTensor(ObservationKey key, ReadOnlySpan<float> values)
    {
        if (!_tensors.TryGetValue(key, out var buffer)) _tensors[key] = buffer = new TensorBuffer(key);
        if (values.Length != buffer.Values.Length)
        {
            RLLog.ErrorOnce(WrongTensorSize, $"{values.Length} values for a tensor of {buffer.Values.Length}.", key.Name);
            return;
        }
        FollowOrder(key.Name);
        float low = key.IsImage ? 0f : -1f;
        for (int i = 0; i < values.Length; i++) buffer.Values[i] = Math.Clamp(values[i], low, 1f);
        var call = _inspecting ? _inspectedTensorCall : _tensorCall;
        call[0] = buffer.Name;
        call[1] = Variant.From(buffer.Values);
        call[2] = buffer.Shape;
        call[3] = key.IsImage;
        if (_inspecting) call[4] = Variant.From(values.ToArray());
        Send(RLContract.Sensor.Writer.AddScaledTensor, call);
        call[1].Dispose();
        if (_inspecting) call[4].Dispose();
    }

    /// <summary>Starts a sensor's write into <paramref name="target"/>, the agent's GDScript writer.</summary>
    internal void Begin(GodotObject target)
    {
        _target = target;
        _recording = target.Get(RLContract.Sensor.Writer.RecordNames).AsBool();
        _inspecting = target.Get(RLContract.Sensor.Writer.Inspect).AsBool();
        _count = 0;
        _names.Clear();
        _ranges.Clear();
        _writes = 0;
        if (_recording) _order.Clear();
        _learnsOrder = _order.Count == 0;
    }

    /// <summary>Hands the values (and, while the layout is recorded, their names and ranges) to the agent's writer.</summary>
    internal void Finish()
    {
        SendValues();
        if (_recording) SendRanges();
    }

    void SendRanges()
    {
        _rangesCall[0] = Variant.CreateFrom(_ranges.ToArray());
        Send(RLContract.Sensor.Writer.NoteRanges, _rangesCall);
        _rangesCall[0].Dispose();
    }

    void SendValues()
    {
        if (_sent.Length != _count) _sent = new float[_count];
        Array.Copy(_values, _sent, _count);
        if (_inspecting)
        {
            SendInspected();
            return;
        }
        if (!_recording)
        {
            _valuesCall[0] = Variant.From(_sent);
            Send(RLContract.Sensor.Writer.AddScaled, _valuesCall);
            _valuesCall[0].Dispose();
            return;
        }
        if (_sentNames.Length != _names.Count) _sentNames = new string[_names.Count];
        _names.CopyTo(_sentNames);
        _namedValuesCall[0] = Variant.From(_sent);
        _namedValuesCall[1] = Variant.From(_sentNames);
        Send(RLContract.Sensor.Writer.AddScaled, _namedValuesCall);
        _namedValuesCall[0].Dispose();
        _namedValuesCall[1].Dispose();
    }

    /// <summary>The values with their names (none once the layout is fixed), each as given and its range.</summary>
    void SendInspected()
    {
        if (_sentNames.Length != (_recording ? _names.Count : 0)) _sentNames = new string[_recording ? _names.Count : 0];
        if (_recording) _names.CopyTo(_sentNames);
        var call = _inspectedValuesCall;
        call[0] = Variant.From(_sent);
        call[1] = Variant.From(_sentNames);
        call[2] = Variant.CreateFrom(_raw.AsSpan(0, _count));
        call[3] = Variant.CreateFrom(_low.AsSpan(0, _count));
        call[4] = Variant.CreateFrom(_high.AsSpan(0, _count));
        Send(RLContract.Sensor.Writer.AddScaled, call);
        foreach (var argument in call) argument.Dispose();
    }

    void FollowOrder(string name)
    {
        if (_learnsOrder) _order.Add(name);
        else if (_writes < _order.Count && _order[_writes] != name)
            _target!.Call(RLContract.Sensor.Writer.NoteOrderChange, name, _order[_writes]);
        _writes++;
    }

    void GrowInspection(int needed)
    {
        int size = Math.Max(_raw.Length * 2, needed);
        Array.Resize(ref _raw, size);
        Array.Resize(ref _low, size);
        Array.Resize(ref _high, size);
    }

    void Send(StringName method, Variant[] arguments) => _target!.Call(method, arguments).Dispose();

    /// <summary>A tensor key's buffer and the arguments that never change between rows: its name and shape as engine values.</summary>
    sealed class TensorBuffer(ObservationKey key)
    {
        public readonly float[] Values = new float[key.DeclaredShape!.Size];
        public readonly Variant Name = Variant.From(key.Name);
        public readonly Variant Shape = Variant.From(key.DeclaredShape!.ToArray());
    }
}
