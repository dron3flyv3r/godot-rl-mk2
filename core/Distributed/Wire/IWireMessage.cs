namespace GodotRL.Distributed.Wire;

/// <summary>
/// One protocol message: a struct with a fixed one-byte <see cref="Id"/>, written after its id and read back whole.
/// A new message is a new struct in <c>core/Distributed/Messages/</c>; <c>tools/codegen.sh</c> regenerates the
/// dispatch (<see cref="WireDispatch"/>, <see cref="WireHandler"/>) from every implementation, and the codegen
/// reports two messages with one id.
/// </summary>
public interface IWireMessage<TSelf> where TSelf : struct, IWireMessage<TSelf>
{
    static abstract byte Id { get; }
    static abstract TSelf Read(ref WireReader reader);
    /// <summary>The payload only; <see cref="WireMessages.Encode{T}"/> writes the id first.</summary>
    void Write(WireBuffer buffer);
}
