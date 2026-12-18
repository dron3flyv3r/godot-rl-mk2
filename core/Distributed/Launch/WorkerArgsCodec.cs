using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace GodotRL.Distributed.Launch;

/// <summary>
/// <see cref="WorkerArgs"/> as one command-line-safe string: <c>v1;endpoint=…;token=…;worker=3;…</c>, each value
/// percent-encoded. Reading checks the version, every field and its range; a bad string throws <see cref="FormatException"/>.
/// </summary>
public static class WorkerArgsCodec
{
    const string Version = "v1";
    const string Endpoint = "endpoint", Token = "token", Worker = "worker", Seed = "seed", Copies = "copies", Run = "run",
        Render = "render", Role = "role";

    public static string Encode(WorkerArgs args)
    {
        ArgumentNullException.ThrowIfNull(args);
        var b = new StringBuilder(Version);
        Add(b, Endpoint, args.LearnerEndpoint);
        Add(b, Token, args.Token);
        Add(b, Worker, args.Worker.ToString(CultureInfo.InvariantCulture));
        Add(b, Seed, args.Seed.ToString(CultureInfo.InvariantCulture));
        Add(b, Copies, args.Copies.ToString(CultureInfo.InvariantCulture));
        Add(b, Run, args.RunId);
        Add(b, Render, args.NeedsRendering ? "1" : "0");
        Add(b, Role, ((int)args.Role).ToString(CultureInfo.InvariantCulture));
        return b.ToString();
    }

    public static WorkerArgs Decode(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var parts = text.Split(';');
        if (parts[0] != Version) throw new FormatException($"Worker arguments start with '{Version}', not '{parts[0]}'.");
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        for (int i = 1; i < parts.Length; i++)
        {
            int eq = parts[i].IndexOf('=');
            if (eq <= 0) throw new FormatException($"Worker argument '{parts[i]}' is not name=value.");
            values[parts[i][..eq]] = Uri.UnescapeDataString(parts[i][(eq + 1)..]);
        }
        var role = (ProcessRole)Whole(values, Role, 0, byte.MaxValue);
        if (role is not (ProcessRole.Worker or ProcessRole.Calibrate)) throw new FormatException($"A worker's role is Worker or Calibrate, not {role}.");
        return new WorkerArgs(
            Text(values, Endpoint),
            Text(values, Token),
            (int)Whole(values, Worker, 1, int.MaxValue),
            Whole(values, Seed, long.MinValue, long.MaxValue),
            (int)Whole(values, Copies, 1, int.MaxValue),
            Text(values, Run),
            Whole(values, Render, 0, 1) == 1,
            role);
    }

    static void Add(StringBuilder b, string name, string value) => b.Append(';').Append(name).Append('=').Append(Uri.EscapeDataString(value));

    static string Text(Dictionary<string, string> values, string name) =>
        values.TryGetValue(name, out var value) ? value : throw new FormatException($"Worker arguments have no '{name}'.");

    static long Whole(Dictionary<string, string> values, string name, long min, long max)
    {
        string text = Text(values, name);
        if (!long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long value) || value < min || value > max)
            throw new FormatException($"Worker argument '{name}' is '{text}', not a whole number from {min} to {max}.");
        return value;
    }
}
