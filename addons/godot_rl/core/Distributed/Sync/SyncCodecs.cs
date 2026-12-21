using GodotRL.Distributed.Wire;

namespace GodotRL.Distributed.Sync;

/// <summary>Codecs for the plain value kinds; a module's own kind brings its own <see cref="ISyncCodec{T}"/>.</summary>
public static class SyncCodecs
{
    public static readonly ISyncCodec<int> Int32 = new Codec<int>(static (b, v) => b.WriteI32(v), static (ref WireReader r) => r.ReadI32());
    public static readonly ISyncCodec<long> Int64 = new Codec<long>(static (b, v) => b.WriteI64(v), static (ref WireReader r) => r.ReadI64());
    public static readonly ISyncCodec<float> Single = new Codec<float>(static (b, v) => b.WriteF32(v), static (ref WireReader r) => r.ReadF32());
    public static readonly ISyncCodec<double> Double = new Codec<double>(static (b, v) => b.WriteF64(v), static (ref WireReader r) => r.ReadF64());
    public static readonly ISyncCodec<bool> Boolean = new Codec<bool>(static (b, v) => b.WriteBool(v), static (ref WireReader r) => r.ReadBool());
    public static readonly ISyncCodec<string> String = new Codec<string>(static (b, v) => b.WriteString(v), static (ref WireReader r) => r.ReadString());

    delegate T ReadFn<T>(ref WireReader reader);

    sealed class Codec<T>(System.Action<WireBuffer, T> write, ReadFn<T> read) : ISyncCodec<T>
    {
        public void Write(WireBuffer buffer, T value) => write(buffer, value);
        public T Read(ref WireReader reader) => read(ref reader);
    }
}
