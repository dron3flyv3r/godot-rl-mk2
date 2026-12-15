using System;
using System.Text.Json;
using GodotRL.Actions;
using GodotRL.Diagnostics;
using GodotRL.Observations;

namespace GodotRL.Models;

/// <summary>Which parts of two signatures differ.</summary>
[Flags]
public enum SignatureParts { None = 0, Observations = 1, Actions = 2, Network = 4, Settings = 8, Format = 16 }

/// <summary>
/// What a policy accepts and produces: observation spec, action spec (with heads), network hash, setting names,
/// format version. Checkpoints, snapshots and models carry it; loading compares it.
/// </summary>
public sealed record PolicySignature(ObservationSpec Observations, ActionSpec Actions, string NetworkHash, string[] Settings, int FormatVersion)
{
    public static readonly DiagnosticCode ObservationsDiffer = new("signature.observations");
    public static readonly DiagnosticCode ActionsDiffer = new("signature.actions");
    public static readonly DiagnosticCode NetworkDiffers = new("signature.network");
    public static readonly DiagnosticCode SettingsDiffer = new("signature.settings");

    public SignatureParts Compare(PolicySignature other) => throw new NotImplementedException();
    /// <summary>One diagnostic per differing part, each naming what differs.</summary>
    public void Check(PolicySignature actual, DiagnosticList diagnostics) => throw new NotImplementedException();

    public void WriteJson(Utf8JsonWriter w) => throw new NotImplementedException();
    public static PolicySignature ReadJson(JsonElement json, DiagnosticList diagnostics) => throw new NotImplementedException();
}
