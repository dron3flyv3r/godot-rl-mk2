namespace GodotRL.Devices;

/// <summary>
/// Work over a range that <see cref="CpuThreads.For"/> may split at any block and hand to threads in any order. The
/// result must not depend on the split. A struct, so work that stays on one thread allocates nothing.
/// </summary>
internal interface IRangeWork
{
    void Run(int start, int end);
}
