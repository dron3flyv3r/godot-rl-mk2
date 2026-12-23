using System;
using GodotRL.Distributed.Messages;
using GodotRL.Distributed.Wire;

namespace GodotRL.Data;

/// <summary>
/// Data that belongs to a trainer's steps but is no column of them, such as team frames. A trainer that has some offers it
/// through <c>Get&lt;IStepAttachment&gt;()</c>: a worker then sends it in a block of its own beside each fragment's steps, and
/// the learner hands it over right before it adds those steps.
/// </summary>
public interface IStepAttachment
{
    FragmentBlockKey Block { get; }
    /// <summary>What belongs to the steps taken last.</summary>
    void WriteTaken(WireBuffer buffer);
    /// <summary>What a worker wrote for the steps added next. Throws <see cref="WireFormatException"/> when it cannot be read.</summary>
    void Receive(ReadOnlySpan<byte> block);
}
