using System;

namespace GodotRL.Tensors;

/// <summary>Per-thread switch for gradient recording.</summary>
public static class Autograd
{
    [ThreadStatic] static int _noGradDepth;

    /// <summary>True when ops record gradients on this thread.</summary>
    public static bool Enabled => _noGradDepth == 0;

    /// <summary>Stops recording until the returned scope is disposed. Nests; allocates nothing.</summary>
    public static NoGradScope NoGrad()
    {
        _noGradDepth++;
        return new NoGradScope(true);
    }

    public readonly struct NoGradScope : IDisposable
    {
        readonly bool _active;
        internal NoGradScope(bool active) => _active = active;
        public void Dispose()
        {
            if (_active) _noGradDepth--;
        }
    }
}
