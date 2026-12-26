using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using GodotRL.Diagnostics;
using GodotRL.Models;

namespace GodotRL.State;

/// <summary>A signature as UTF-8 JSON, the form checkpoints and snapshots carry.</summary>
internal static class SignatureBytes
{
    public static byte[] Of(PolicySignature signature)
    {
        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer)) signature.WriteJson(json);
        return buffer.ToArray();
    }

    public static bool TryRead(ReadOnlyMemory<byte> json, DiagnosticList diagnostics, out PolicySignature signature)
    {
        var found = new DiagnosticList();
        try
        {
            using var document = JsonDocument.Parse(json);
            signature = PolicySignature.ReadJson(document.RootElement, found);
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            found.Error(CheckpointFile.Format, "signature", $"The signature is not readable: {e.Message}");
            signature = null!;
        }
        diagnostics.AddRange(found);
        return !found.HasErrors;
    }
}
