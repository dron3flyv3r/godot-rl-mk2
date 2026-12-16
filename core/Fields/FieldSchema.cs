using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GodotRL.Diagnostics;
using GodotRL.Discovery;

namespace GodotRL.Fields;

/// <summary>
/// The typed fields of a type (by reflection, cached) or of a list of slots (fields without a CLR type: GDScript
/// parameter sets, outside tools). Slots sit one after another in a flat row of <see cref="Size"/> floats.
/// </summary>
public class FieldSchema
{
    static readonly ConcurrentDictionary<Type, FieldSchema> Cache = new();

    private protected FieldSchema(IReadOnlyList<FieldSlot> slots, DiagnosticList diagnostics)
    {
        Slots = slots;
        Diagnostics = diagnostics;
        Size = slots.Count == 0 ? 0 : slots[^1].Offset + slots[^1].Size;
    }

    /// <summary>Reflection, once per type; cached. A struct's schema is a <see cref="FieldSchema{T}"/>.</summary>
    public static FieldSchema For(Type type) => Cache.GetOrAdd(type, static t =>
        t.IsValueType && !t.IsPrimitive && !t.IsEnum && Nullable.GetUnderlyingType(t) is null
            ? (FieldSchema)typeof(FieldSchema<>).MakeGenericType(t).GetMethod(nameof(FieldSchema<int>.Build), BindingFlags.NonPublic | BindingFlags.Static)!
                .Invoke(null, [true])!
            : new FieldSchema(BindFields(t, out var problems), problems));

    public static FieldSchema<T> For<T>() where T : struct => (FieldSchema<T>)For(typeof(T));

    /// <summary>
    /// A schema of slots bound elsewhere (the curriculum codec binds GDScript fields through
    /// <c>Catalog&lt;ValueKind&gt;.Get(id).Bind(...)</c>). Offsets are reassigned in order; duplicate names are
    /// <see cref="FieldCodes.DuplicateName"/> (the later slot is left out).
    /// </summary>
    public static FieldSchema From(IReadOnlyList<FieldSlot> slots, DiagnosticList diagnostics)
    {
        var problems = new DiagnosticList();
        var placed = new List<FieldSlot>(slots.Count);
        var names = new HashSet<string>(StringComparer.Ordinal);
        int offset = 0;
        foreach (var slot in slots)
        {
            if (!names.Add(slot.Name))
            {
                problems.Error(FieldCodes.DuplicateName, slot.Name, $"Two fields are named '{slot.Name}'.");
                continue;
            }
            placed.Add(slot.At(offset));
            offset += slot.Size;
        }
        diagnostics.AddRange(problems);
        return new FieldSchema(placed, problems);
    }

    public IReadOnlyList<FieldSlot> Slots { get; }
    public DiagnosticList Diagnostics { get; }
    /// <summary>Floats of one flat row.</summary>
    public int Size { get; }

    public FieldSlot? Find(string name)
    {
        foreach (var slot in Slots)
            if (slot.Name == name) return slot;
        return null;
    }

    /// <summary>
    /// The public instance fields of <paramref name="type"/>, base classes first, each class in declaration order;
    /// names starting with <c>_</c> are skipped.
    /// </summary>
    private protected static IReadOnlyList<FieldSlot> BindFields(Type type, out DiagnosticList problems) =>
        BindFields(type, out problems, out _);

    private protected static IReadOnlyList<FieldSlot> BindFields(Type type, out DiagnosticList problems, out IReadOnlyList<FieldInfo> fields)
    {
        problems = new DiagnosticList();
        var slots = new List<FieldSlot>();
        var bound = new List<FieldInfo>();
        var names = new HashSet<string>(StringComparer.Ordinal);
        int offset = 0;
        foreach (var field in FieldsBaseFirst(type))
        {
            string path = $"{type.Name}.{field.Name}";
            if (field.IsInitOnly)
            {
                problems.Error(FieldCodes.Readonly, path, "A readonly field cannot be written by training; drop 'readonly'.");
                continue;
            }
            var kind = KindFor(field.FieldType, path, problems);
            if (kind is null) continue;
            var slot = kind.Bind(DeclarationOf(field, path), problems).At(offset);
            if (!names.Add(slot.Name))
            {
                problems.Error(FieldCodes.DuplicateName, path, $"Two fields are named '{slot.Name}'.");
                continue;
            }
            slots.Add(slot);
            bound.Add(field);
            offset += slot.Size;
        }
        if (slots.Count == 0 && !problems.HasErrors)
            problems.Error(FieldCodes.NoFields, type.Name,
                $"{type.Name} has no public fields. Supported types: {string.Join(", ", Catalog<ValueKind>.All.Select(k => k.Label))}.");
        fields = bound;
        return slots;
    }

    static FieldDeclaration DeclarationOf(FieldInfo field, string path) =>
        new(field.Name, field.FieldType, field.GetCustomAttribute<RangeAttribute>(), field.GetCustomAttribute<ChoicesAttribute>(),
            field.FieldType.IsEnum ? EnumKind.DeclaredNames(field.FieldType) : null, path);

    /// <summary>The one value kind that accepts <paramref name="clrType"/>; none or two are diagnostics.</summary>
    internal static ValueKind? KindFor(Type clrType, string path, DiagnosticList problems)
    {
        ValueKind? found = null;
        foreach (var kind in Catalog<ValueKind>.All)
        {
            if (!kind.Accepts(clrType)) continue;
            if (found is not null)
            {
                problems.Error(FieldCodes.AmbiguousKind, path, $"Both '{found.Id}' and '{kind.Id}' accept {clrType.Name}.");
                return null;
            }
            found = kind;
        }
        if (found is null)
            problems.Error(FieldCodes.UnsupportedType, path,
                $"{clrType.Name} is not a field type. Supported: {string.Join(", ", Catalog<ValueKind>.All.Select(k => k.Label))}.");
        return found;
    }

    static IEnumerable<FieldInfo> FieldsBaseFirst(Type type)
    {
        var chain = new List<Type>();
        for (var t = type; t is not null && t != typeof(object) && t != typeof(ValueType); t = t.BaseType) chain.Add(t);
        chain.Reverse();
        foreach (var t in chain)
            foreach (var f in t.GetFields(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly).OrderBy(f => f.MetadataToken))
                if (!f.Name.StartsWith('_')) yield return f;
    }
}

/// <summary>
/// A schema over a CLR type, with allocation-free reads and writes of the flat row. A member whose CLR type differs
/// from its kind's <c>T</c> gets one accessor compiled when the schema is built: <c>double</c> ↔ <c>float</c>
/// (<see cref="FloatKind"/>), <c>long</c> ↔ <c>int</c> (<see cref="IntKind"/>, checked against the field's range at
/// bind), an enum ↔ <c>long</c> through its underlying value (<see cref="EnumKind"/>). No conversion boxes.
/// </summary>
public sealed class FieldSchema<T> : FieldSchema where T : struct
{
    readonly SlotAccessor<T>[] _accessors;

    FieldSchema(IReadOnlyList<FieldSlot> slots, DiagnosticList diagnostics, SlotAccessor<T>[] accessors) : base(slots, diagnostics) =>
        _accessors = accessors;

    /// <summary>True when every field is read and written at its byte offset (no reflection, no allocation).</summary>
    public bool IsFast { get; private init; }

    /// <summary>The fields of <paramref name="value"/> into <paramref name="flat"/> (at least <see cref="FieldSchema.Size"/> floats).</summary>
    public void Read(in T value, Span<float> flat)
    {
        if (flat.Length < Size) throw new ArgumentException($"The row holds {flat.Length} floats; the schema needs {Size}.", nameof(flat));
        foreach (var accessor in _accessors) accessor.Read(in value, flat.Slice(accessor.Slot.Offset, accessor.Slot.Size));
    }

    /// <summary>The fields of <paramref name="value"/> from <paramref name="flat"/>; other members keep their values.</summary>
    public void Write(ref T value, ReadOnlySpan<float> flat)
    {
        if (flat.Length < Size) throw new ArgumentException($"The row holds {flat.Length} floats; the schema needs {Size}.", nameof(flat));
        foreach (var accessor in _accessors) accessor.Write(ref value, flat.Slice(accessor.Slot.Offset, accessor.Slot.Size));
    }

    /// <summary>A new schema (not cached); <paramref name="fastAccess"/> false forces the reflection accessors (tests).</summary>
    internal static FieldSchema<T> Build(bool fastAccess)
    {
        var slots = BindFields(typeof(T), out var problems, out var fields);
        var accessors = new SlotAccessor<T>[slots.Count];
        bool fast = fastAccess;
        for (int i = 0; i < slots.Count && fast; i++)
            fast = SlotAccessors.TryFast(fields[i], slots[i], out accessors[i]!);
        if (!fast)
        {
            for (int i = 0; i < slots.Count; i++) accessors[i] = SlotAccessors.Reflection<T>(fields[i], slots[i]);
            if (fastAccess)
                problems.Info(FieldCodes.SlowAccess, typeof(T).Name,
                    "Fields are read through reflection (correct, but each decision allocates).");
        }
        return new FieldSchema<T>(slots, problems, accessors) { IsFast = fast };
    }
}
