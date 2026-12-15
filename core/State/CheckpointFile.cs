using System;
using GodotRL.Diagnostics;
using GodotRL.Models;

namespace GodotRL.State;

/// <summary>
/// The .rlckpt file: <c>"GDRLCKPT"</c>, u16 version, signature JSON, framework version, one state blob.
/// Written to <c>path.tmp</c> and moved, so a crash never corrupts the last good file.
/// </summary>
public static class CheckpointFile
{
    public const ushort FormatVersion = 2;
    public static readonly DiagnosticCode Format = new("checkpoint.format");

    public static void Write(string path, IStateful root, PolicySignature signature) => throw new NotImplementedException();

    /// <summary>Checks the signature before any weight loads, then loads <paramref name="root"/>.</summary>
    public static DiagnosticList Read(string path, IStateful root, PolicySignature expected) => throw new NotImplementedException();

    public static PolicySignature ReadSignature(string path) => throw new NotImplementedException();
}
