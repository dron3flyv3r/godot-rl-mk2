using System;

namespace GodotRL.Tools;

/// <summary>The files one action writes, kept aside until <see cref="Finish"/> puts all of them in place.</summary>
public abstract class ToolFiles : IDisposable
{
    public abstract void Text(string name, string text, string about = "");
    public abstract void Bytes(string name, ReadOnlySpan<byte> bytes, string about = "");
    public abstract Files Finish();
    public abstract void Dispose();
}
