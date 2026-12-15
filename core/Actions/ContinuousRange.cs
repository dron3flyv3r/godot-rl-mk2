using System;

namespace GodotRL.Actions;

/// <summary>A continuous branch's range. The only place the network-unit ↔ agent-unit math exists in C#.</summary>
public readonly record struct ContinuousRange(float Low, float High)
{
    public const float MinLogStd = -20f;
    public const float MaxLogStd = 2f;

    public float Scale => (High - Low) * 0.5f;
    public float Shift => (High + Low) * 0.5f;
    /// <summary>[-1, 1] to [Low, High].</summary>
    public float FromUnit(float u) => u * Scale + Shift;
    public float ToUnit(float v) => (v - Shift) / Scale;
    public float FromSquashed(float u) => FromUnit(MathF.Tanh(u));
    public float StdToAgent(float unitStd) => unitStd * Scale;
    public static float ClampLogStd(float logStd) => Math.Clamp(logStd, MinLogStd, MaxLogStd);
}
