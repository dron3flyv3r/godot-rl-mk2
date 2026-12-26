using System;

namespace GodotRL.Tools;

/// <summary>What one tool keeps between openings, per run or model.</summary>
public sealed class ToolStorage
{
    public T? Load<T>() where T : class => throw new NotImplementedException();
    public void Save<T>(T value) where T : class => throw new NotImplementedException();
}
