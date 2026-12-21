using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using GodotRL.Actions;
using GodotRL.Diagnostics;
using GodotRL.Keys;
using GodotRL.Observations;
using GodotRL.Policies;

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
    public static readonly DiagnosticCode ObservationsDiffer = new("signature.observations", Severity.Error,
        "The saved policy was trained with other observations than the agents have now.",
        "Resume only with the observations the run was trained with, or start a new run.");
    public static readonly DiagnosticCode ActionsDiffer = new("signature.actions", Severity.Error,
        "The saved policy was trained with other actions than the agents have now.",
        "Resume only with the actions the run was trained with, or start a new run.");
    public static readonly DiagnosticCode NetworkDiffers = new("signature.network", Severity.Error,
        "The saved policy has another network than the behavior has now.",
        "Resume with the network the run was trained with, or start a new run. A field you renamed or a layer you moved loads under its new name when the network lists the rename (_renames() in GDScript, Renames() in C#); the message names the one to add.");
    public static readonly DiagnosticCode SettingsDiffer = new("signature.settings", Severity.Error,
        "The saved policy was trained with other settings that change what it computes.",
        "Resume with the settings the run was trained with, or start a new run.");
    public static readonly DiagnosticCode FormatDiffers = new("signature.format", Severity.Error,
        "The saved policy is in another format version.",
        "Start a new run; a saved policy of another format cannot be resumed.");

    /// <summary>The signature of a trainable policy with these settings, in the newest format.</summary>
    public static PolicySignature Of(PolicyModel policy, IReadOnlyList<Setting> settings)
    {
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentNullException.ThrowIfNull(settings);
        return new(policy.Observations, policy.Actions.Spec, policy.Graph.Hash(), settings.Select(s => s.Name).ToArray(),
                   Discovery.FormatVersion.NewestReadable);
    }

    public SignatureParts Compare(PolicySignature other)
    {
        ArgumentNullException.ThrowIfNull(other);
        var parts = SignatureParts.None;
        if (!Observations.Equals(other.Observations)) parts |= SignatureParts.Observations;
        if (!Actions.Equals(other.Actions)) parts |= SignatureParts.Actions;
        if (NetworkHash != other.NetworkHash) parts |= SignatureParts.Network;
        if (!Settings.AsSpan().SequenceEqual(other.Settings)) parts |= SignatureParts.Settings;
        if (FormatVersion != other.FormatVersion) parts |= SignatureParts.Format;
        return parts;
    }

    /// <summary>One diagnostic per differing part, each naming what differs.</summary>
    public void Check(PolicySignature actual, DiagnosticList diagnostics)
    {
        ArgumentNullException.ThrowIfNull(actual);
        ArgumentNullException.ThrowIfNull(diagnostics);
        var parts = Compare(actual);
        if (parts.HasFlag(SignatureParts.Observations))
            diagnostics.Error(ObservationsDiffer, "observations", $"Expected {Describe(Observations)}; got {Describe(actual.Observations)}.");
        if (parts.HasFlag(SignatureParts.Actions))
            diagnostics.Error(ActionsDiffer, "actions", $"Expected {Describe(Actions)}; got {Describe(actual.Actions)}.");
        if (parts.HasFlag(SignatureParts.Network))
            diagnostics.Error(NetworkDiffers, "network", $"Expected network {NetworkHash}; got {actual.NetworkHash}.");
        if (parts.HasFlag(SignatureParts.Settings))
            diagnostics.Error(SettingsDiffer, "settings", $"Expected settings [{string.Join(", ", Settings)}]; got [{string.Join(", ", actual.Settings)}].");
        if (parts.HasFlag(SignatureParts.Format))
            diagnostics.Error(FormatDiffers, "format", $"Expected format {FormatVersion}; got {actual.FormatVersion}.");
    }

    static string Describe(ObservationSpec spec) =>
        string.Join(", ", spec.Inputs.Select(i => $"{i.Name} {spec.ShapeOf(i)}"))
        + (spec.Names.Count > 0 ? $" named [{string.Join(", ", spec.Names)}]" : "");

    static string Describe(ActionSpec spec) =>
        "[" + string.Join(", ", spec.Branches.Select(b =>
            $"{b.Name ?? "?"}: {b.Kind.ToString().ToLowerInvariant()} {b.Size}{(b.Head is { } h ? " " + h.Id : "")}")) + "]";

    /// <summary><c>{"observations", "actions", "network", "settings", "format"}</c>.</summary>
    public void WriteJson(Utf8JsonWriter w)
    {
        ArgumentNullException.ThrowIfNull(w);
        w.WriteStartObject();
        w.WritePropertyName("observations");
        Observations.WriteJson(w);
        w.WritePropertyName("actions");
        Actions.WriteJson(w);
        w.WriteString("network", NetworkHash);
        w.WriteStartArray("settings");
        foreach (var s in Settings) w.WriteStringValue(s);
        w.WriteEndArray();
        w.WriteNumber("format", FormatVersion);
        w.WriteEndObject();
    }

    public static PolicySignature ReadJson(JsonElement json, DiagnosticList diagnostics)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);
        try
        {
            var data = HeaderJson.Object(json, "signature");
            return new PolicySignature(
                ObservationSpec.ReadJson(data.Value("observations"), diagnostics),
                ActionSpec.ReadJson(data.Value("actions"), diagnostics),
                data.Text("network"), data.Strings("settings").ToArray(), data.Whole("format"));
        }
        catch (DiagnosticException e)
        {
            diagnostics.AddRange(e.Diagnostics);
            return new PolicySignature(ObservationSpec.Vector(0), new ActionSpec(), "", [], 0);
        }
    }
}
