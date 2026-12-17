using System;
using System.Reflection;
using System.Threading;

namespace GodotRL.Discovery;

/// <summary>Counts the extension assemblies that loaded, so an <see cref="ExtensionCache{T}"/> can tell it is out of date.</summary>
internal static class ExtensionVersion
{
    static int _current;

    static ExtensionVersion() => AssemblyUnload.Subscribe<AssemblyLoadEventHandler>(OnAssemblyLoad,
        add: h => AppDomain.CurrentDomain.AssemblyLoad += h,
        remove: h => AppDomain.CurrentDomain.AssemblyLoad -= h);

    public static int Current => Volatile.Read(ref _current);

    static void OnAssemblyLoad(object? sender, AssemblyLoadEventArgs e)
    {
        if (e.LoadedAssembly.IsDefined(typeof(GodotRLExtensionAttribute))) Interlocked.Increment(ref _current);
    }
}
