using System;
using System.Collections.Generic;
using GodotRL.Diagnostics;
using GodotRL.Discovery;

namespace GodotRL.Fields;

/// <summary>
/// The checks every value kind passes, built-in or outside: it binds without problems and is reachable by id; for each
/// sample the flat form, the plain-data form (typed and untyped) and the observation round-trip or stay in bounds;
/// <c>Check</c> accepts it; and <c>Encode</c>/<c>Decode</c>/<c>Observe</c> allocate nothing. Returns what failed.
/// </summary>
public static class ValueKindConformance
{
    public static IReadOnlyList<string> Run<T>(ValueKind<T> kind, FieldDeclaration declaration, IReadOnlyList<T> samples,
                                               Func<T, T, bool>? equal = null) where T : unmanaged
    {
        equal ??= EqualityComparer<T>.Default.Equals;
        var failures = new List<string>();
        var problems = new DiagnosticList();
        var slot = kind.Bind(declaration, problems);
        if (problems.HasErrors) failures.Add($"binding {declaration.Name}: {problems}");
        if (!Catalog<ValueKind>.TryGet(kind.Id, out var found) || found.GetType() != kind.GetType())
            failures.Add($"'{kind.Id}' is not reachable through Catalog<ValueKind>.");
        if (slot.Size != (slot.Space.IsDiscrete ? 1 : slot.Space.Size))
            failures.Add($"slot size {slot.Size} does not match space {slot.Space}.");

        var flat = new float[slot.Size];
        var observed = new float[kind.ObservedSize(slot) + 1];
        foreach (var sample in samples)
        {
            kind.Encode(sample, slot, flat);
            if (!equal(kind.Decode(flat, slot), sample)) failures.Add($"flat round trip of {kind.Format(sample, slot)}");

            var data = new DiagnosticList();
            if (!equal(kind.FromData(kind.ToData(sample, slot), slot, data), sample) || data.All.Count > 0)
                failures.Add($"plain data round trip of {kind.Format(sample, slot)} {data}");

            var untyped = new float[slot.Size];
            ValueKind plain = kind;
            plain.FromData(plain.ToData(flat, slot), slot, untyped, data);
            if (!equal(kind.Decode(untyped, slot), sample) || data.All.Count > 0)
                failures.Add($"untyped plain data round trip of {kind.Format(sample, slot)} {data}");

            Array.Fill(observed, float.NaN);
            kind.Observe(sample, slot, observed);
            for (int i = 0; i < observed.Length - 1; i++)
                if (!float.IsFinite(observed[i]) || (slot.Space.IsBounded && Math.Abs(observed[i]) > 1f))
                    failures.Add($"observation {i} of {kind.Format(sample, slot)} is {observed[i]}");
            if (!float.IsNaN(observed[^1])) failures.Add($"Observe writes more than ObservedSize ({observed.Length - 1}) values.");

            var check = new DiagnosticList();
            kind.Check(sample, slot, check);
            if (check.HasErrors) failures.Add($"Check refuses {kind.Format(sample, slot)}: {check}");
        }

        if (samples.Count > 0 && AllocatedBytes(kind, slot, samples[0], flat, observed) is > 0 and var bytes)
            failures.Add($"Encode/Decode/Observe allocate {bytes} bytes.");
        return failures;
    }

    static long AllocatedBytes<T>(ValueKind<T> kind, FieldSlot slot, T sample, float[] flat, float[] observed) where T : unmanaged
    {
        Cycle();
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) Cycle();
        return GC.GetAllocatedBytesForCurrentThread() - before;

        void Cycle()
        {
            kind.Encode(sample, slot, flat);
            var back = kind.Decode(flat, slot);
            kind.Observe(back, slot, observed);
        }
    }
}
