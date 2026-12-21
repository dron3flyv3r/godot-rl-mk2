using System;
using System.Runtime.Loader;
using System.Threading;
using GodotRL.Diagnostics;

namespace GodotRL.Discovery;

/// <summary>
/// Cleanup that runs just before the editor unloads the project's C# assemblies, which it does after every build. An
/// event that outlives them (a static .NET event such as <see cref="AppDomain.AssemblyLoad"/>), a timer or a thread
/// keeps them loaded, and Godot then asks for an editor restart. For game code and editor tools as much as the plugin.
/// </summary>
public static class AssemblyUnload
{
    static readonly AssemblyLoadContext Context = AssemblyLoadContext.GetLoadContext(typeof(AssemblyUnload).Assembly)!;

    /// <summary>Runs <paramref name="cleanup"/> once: before the unload, or when the result is disposed.</summary>
    public static IDisposable Run(Action cleanup) => new Registration(cleanup);

    /// <summary>
    /// Subscribes <paramref name="handler"/> now and unsubscribes it before the unload, or when the result is disposed.
    /// A handler on an object keeps that object alive until then: dispose the result when the object is done.
    /// </summary>
    public static IDisposable Subscribe<THandler>(THandler handler, Action<THandler> add, Action<THandler> remove)
        where THandler : Delegate
    {
        add(handler);
        return Run(() => remove(handler));
    }

    sealed class Registration : IDisposable
    {
        Action? _cleanup;

        public Registration(Action cleanup)
        {
            _cleanup = cleanup;
            Context.Unloading += OnUnloading;
        }

        public void Dispose()
        {
            Context.Unloading -= OnUnloading;
            Interlocked.Exchange(ref _cleanup, null)?.Invoke();
        }

        void OnUnloading(AssemblyLoadContext context)
        {
            try { Dispose(); }
            catch (Exception e) { RLLog.Error($"A cleanup before the C# assemblies unload failed: {e}"); }
        }
    }
}
