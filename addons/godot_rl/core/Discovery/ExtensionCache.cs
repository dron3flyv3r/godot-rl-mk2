using System;

namespace GodotRL.Discovery;

/// <summary>A value built from the extension assemblies at its first read, and again after another one loads.</summary>
internal sealed class ExtensionCache<T>(Func<T> build) where T : class
{
    sealed record Entry(T Value, int Version);

    readonly object _gate = new();
    volatile Entry? _entry;

    public T Value
    {
        get
        {
            var entry = _entry;
            if (entry is not null && entry.Version == ExtensionVersion.Current) return entry.Value;
            lock (_gate)
            {
                int versionBeforeBuild = ExtensionVersion.Current;
                entry = _entry;
                if (entry is null || entry.Version != versionBeforeBuild)
                    _entry = entry = new Entry(build(), versionBeforeBuild);
                return entry.Value;
            }
        }
    }
}
