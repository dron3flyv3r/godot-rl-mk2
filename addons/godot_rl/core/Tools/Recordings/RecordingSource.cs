using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using GodotRL.Models;

namespace GodotRL.Tools;

/// <summary>
/// The model that played while the recording was made: its file name, the hash of its network and the SHA-256 of its weights, which tell
/// whether another file is that same model.
/// </summary>
public sealed record RecordingSource(string ModelFile, string SignatureHash, string WeightsHash)
{
    /// <summary>What the recorder writes about this file.</summary>
    internal static RecordingSource Of(string path, ModelFile model) =>
        new(Path.GetFileName(path), model.Header.Signature.NetworkHash,
            Convert.ToHexStringLower(SHA256.HashData(MemoryMarshal.AsBytes(model.Weights.AsSpan()))));
}
