using System.Collections.Generic;
using GodotRL.Diagnostics;
using GodotRL.Distributed.Wire;

namespace GodotRL.Distributed.Messages;

/// <summary>
/// A worker's game wrote steps that its trainer refused (an image on another scale, a mask that allows nothing), so the
/// worker collects no more for the behavior. The learner ends the behavior for the whole run with <see cref="Problems"/>;
/// another process would play the same game and find the same.
/// </summary>
public readonly record struct StepsRefused(ushort Handle, IReadOnlyList<Diagnostic> Problems) : IWireMessage<StepsRefused>
{
    public static byte Id => 13;

    public static StepsRefused Read(ref WireReader reader)
    {
        ushort handle = reader.ReadU16();
        var problems = new List<Diagnostic>();
        for (int left = reader.ReadU16(); left > 0; left--)
            problems.Add(new Diagnostic((Severity)reader.ReadTag((byte)Severity.Error, nameof(Severity)), DiagnosticCode.Named(reader.ReadString()),
                reader.ReadString(), reader.ReadString()));
        return new(handle, problems);
    }

    public void Write(WireBuffer buffer)
    {
        buffer.WriteU16(Handle);
        buffer.WriteU16((ushort)Problems.Count);
        foreach (var problem in Problems)
        {
            buffer.WriteU8((byte)problem.Severity);
            buffer.WriteString(problem.Code.Name);
            buffer.WriteString(problem.Path);
            buffer.WriteString(problem.Message);
        }
    }
}
