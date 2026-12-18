using System;

namespace GodotRL.Observations;

/// <summary>
/// On a sensor type: it reads rendered pixels (a camera or viewport sensor), so it cannot run in a <c>--headless</c>
/// process. A worker layout that holds one asks its launcher for rendering workers
/// (<c>WorkerArgs.NeedsRendering</c>); a launcher that cannot render reports <c>multiprocess.needs_rendering</c>.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = true, AllowMultiple = false)]
public sealed class RequiresRenderingAttribute : Attribute;
