using System;
using GodotRL.Diagnostics;
using GodotRL.Distributed.Wire;
using GodotRL.State;

namespace GodotRL.Distributed.Sync;

/// <summary>
/// Carries a value as a state blob, the format checkpoints use: the one place a <see cref="StateWriter"/> becomes wire
/// bytes and back. A blob that cannot be read is a <see cref="WireFormatException"/>, the wire's one decode-failure rule.
/// </summary>
public abstract class StateBlobCodec<T> : ISyncCodec<T>
{
    public void Write(WireBuffer buffer, T value)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        var w = new StateWriter();
        Save(w, value);
        buffer.WriteBlob(w.ToBytes());
    }

    public T Read(ref WireReader reader)
    {
        var r = StateReader.FromBytes(reader.ReadBlob(), new DiagnosticList());
        T value;
        try
        {
            value = Load(r);
        }
        catch (DiagnosticException problem)
        {
            throw new WireFormatException($"A synced {typeof(T).Name} cannot be read: {problem.Message}");
        }
        if (r.Diagnostics.HasErrors) throw new WireFormatException($"A synced {typeof(T).Name} cannot be read: {r.Diagnostics}");
        return value;
    }

    protected abstract void Save(StateWriter w, T value);
    /// <summary>Reads the value back; report what is wrong in <c>r.Diagnostics</c> or throw a <see cref="DiagnosticException"/>.</summary>
    protected abstract T Load(StateReader r);
}
