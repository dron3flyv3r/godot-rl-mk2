using System;

namespace GodotRL.Distributed.Wire;

/// <summary>Encoding and sending: one message is its id byte, then its payload.</summary>
public static class WireMessages
{
    /// <summary>Clears <paramref name="buffer"/> and writes <paramref name="message"/> into it (id first).</summary>
    public static ReadOnlySpan<byte> Encode<T>(in T message, WireBuffer buffer) where T : struct, IWireMessage<T>
    {
        buffer.Clear();
        buffer.WriteU8(T.Id);
        message.Write(buffer);
        return buffer.Written;
    }

    public static void Send<T>(this IMessageChannel channel, in T message, WireBuffer buffer) where T : struct, IWireMessage<T> =>
        channel.Send(Encode(message, buffer));

    /// <summary>The id of an encoded message.</summary>
    public static byte IdOf(ReadOnlySpan<byte> message) =>
        message.Length > 0 ? message[0] : throw new WireFormatException("An empty message has no id.");

    /// <summary>Decodes a message known to be a <typeparamref name="T"/> (tests, a reply awaited by type).</summary>
    public static T Decode<T>(ReadOnlyMemory<byte> message) where T : struct, IWireMessage<T>
    {
        if (IdOf(message.Span) != T.Id) throw new WireFormatException($"Expected message {T.Id}, got {message.Span[0]}.");
        var reader = new WireReader(message[1..]);
        var decoded = T.Read(ref reader);
        reader.ExpectEnd();
        return decoded;
    }
}
