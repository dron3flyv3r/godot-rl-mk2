using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using GodotRL.Distributed.Layout;
using GodotRL.Models;

namespace GodotRL.Distributed.Calibration;

/// <summary>Builds the <see cref="LayoutKey"/> a cached layout is valid for.</summary>
public static class LayoutKeys
{
    /// <summary>The scene, the hash of the behaviors' signatures, this machine's cores and the plugin's version.</summary>
    public static LayoutKey Of(string scene, IEnumerable<PolicySignature> signatures, int? cores = null, string? pluginVersion = null) =>
        new(scene, HashOf(signatures), cores ?? Environment.ProcessorCount, pluginVersion ?? GodotRLInfo.Version);

    /// <summary>A short stable hash of the signatures; the same set in any order gives the same hash.</summary>
    public static string HashOf(IEnumerable<PolicySignature> signatures)
    {
        ArgumentNullException.ThrowIfNull(signatures);
        var texts = new List<string>();
        foreach (var signature in signatures) texts.Add(Json(signature));
        texts.Sort(StringComparer.Ordinal);
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', texts)));
        return Convert.ToHexString(hash, 0, 8).ToLowerInvariant();
    }

    static string Json(PolicySignature signature)
    {
        using var stream = new System.IO.MemoryStream();
        using (var writer = new Utf8JsonWriter(stream)) signature.WriteJson(writer);
        return Encoding.UTF8.GetString(stream.ToArray());
    }
}
