using GodotRL.Distributed.Messages;
using GodotRL.Distributed.Wire;

namespace GodotRL.Distributed.Calibration;

/// <summary>
/// What one trial worker measured, sent once in a <see cref="Fragment"/> extension block (<see cref="Key"/>): its speed
/// over the measuring time, the agents it runs in all its copies, its copies, and the isolation verdict (only when it ran
/// more than one copy).
/// </summary>
public readonly record struct TrialReport(float StepsPerSecond, int Agents, int Copies, bool IsolationLeak, string IsolationReason)
{
    public static readonly FragmentBlockKey Key = new("calibration/trial");

    public void Write(WireBuffer buffer)
    {
        buffer.WriteF32(StepsPerSecond);
        buffer.WriteI32(Agents);
        buffer.WriteI32(Copies);
        buffer.WriteBool(IsolationLeak);
        buffer.WriteString(IsolationReason);
    }

    public static TrialReport Read(ref WireReader reader)
    {
        var report = new TrialReport(reader.ReadF32(), reader.ReadI32(), reader.ReadI32(), reader.ReadBool(), reader.ReadString());
        reader.ExpectEnd();
        return report;
    }

    /// <summary>The <see cref="Fragment"/> that carries this report (no steps, no statistics).</summary>
    public Fragment ToFragment(WireBuffer scratch)
    {
        scratch.Clear();
        FragmentBlocks.Begin(scratch, 1);
        var block = new WireBuffer(64);
        Write(block);
        FragmentBlocks.Write(scratch, Key, block.Written);
        return new Fragment(0, 0, 0, Agents, default, default, default, scratch.WrittenMemory.ToArray());
    }

    /// <summary>The report in <paramref name="fragment"/>; false when it carries none.</summary>
    public static bool TryRead(in Fragment fragment, out TrialReport report)
    {
        report = default;
        if (!FragmentBlocks.TryFind(fragment.Blocks, Key, out var block)) return false;
        var reader = new WireReader(block);
        report = Read(ref reader);
        return true;
    }
}
