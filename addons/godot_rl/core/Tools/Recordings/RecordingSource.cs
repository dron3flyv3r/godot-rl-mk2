using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using GodotRL.Data;
using GodotRL.Models;
using GodotRL.Training.Session;

namespace GodotRL.Tools;

/// <summary>
/// The model that played while the recording was made: its file name, the hash of its network and the SHA-256 of its weights, which tell
/// whether another file is that same model.
/// </summary>
public sealed record RecordingSource(string ModelFile, string SignatureHash, string WeightsHash)
{
    /// <summary>The name of the run the model is from; empty when the recording does not say.</summary>
    public string Run { get; init; } = "";

    /// <summary>Whether the model brings each observation to a scale of its own before its first layer; null when the recording does not say.</summary>
    public bool? ScalesInputs { get; init; }

    /// <summary>What the recorder writes about this file.</summary>
    internal static RecordingSource Of(string path, ModelFile model) =>
        new(Path.GetFileName(path), model.Header.Signature.NetworkHash,
            Convert.ToHexStringLower(SHA256.HashData(MemoryMarshal.AsBytes(model.Weights.AsSpan()))))
        {
            Run = model.Header.Metadata.GetValueOrDefault(ModelOrigin.Run) ?? "",
            ScalesInputs = ObservationNormalizer.IsPartOf(model.Header.Graph),
        };
}
