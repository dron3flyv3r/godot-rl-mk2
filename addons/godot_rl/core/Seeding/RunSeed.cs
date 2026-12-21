using System;

namespace GodotRL.Seeding;

/// <summary>
/// The seed a run is asked to use: <see cref="Random"/> picks a new one for every run, any other value is used as it is.
/// A picked seed stays within an int's range, so it survives run.json's readers (GDScript reads JSON numbers as doubles)
/// and can be typed back in to repeat the run.
/// </summary>
public static class RunSeed
{
    public const long Random = -1;

    public static long Resolve(long requested) => requested == Random ? System.Random.Shared.Next() : requested;
}
