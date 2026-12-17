using System;
using System.Collections.Generic;
using GodotRL.Diagnostics;
using GodotRL.Discovery;
using GodotRL.Fields;
using GodotRL.Seeding;
using GodotRL.State;

namespace GodotRL.Curriculum;

/// <summary>
/// An immutable table: the stage, its label and version, and one distribution per field of the parameter
/// schema. Same table, same rng state, same draw. Serialized for checkpoints and workers.
/// <para>Revisits: with <see cref="RevisitShare"/> &gt; 0, a draw replays one of <see cref="Revisits"/> (picked
/// uniformly) with that probability. The draw then carries the revisited table's stage and label, this table's
/// version and <c>Revisit = true</c>, so it never counts for the current stage's goal.</para>
/// </summary>
public sealed class ParamTable
{
    /// <summary>A saved table's fields are not the fields it is read with.</summary>
    public static readonly DiagnosticCode FieldsDiffer = new("curriculum.table_fields", Severity.Error,
        "The curriculum's values do not fit the parameter script's fields (they were saved for other fields, or a value kind cannot draw a field).",
        "Set the lesson values again for the parameter script's current fields.");

    public ParamTable(StageRef stage, string label, TableVersion version, FieldSchema fields, IReadOnlyList<ParamDistribution> values)
    {
        ArgumentNullException.ThrowIfNull(fields);
        ArgumentNullException.ThrowIfNull(values);
        if (values.Count != fields.Slots.Count)
            throw new ArgumentException($"The table has {values.Count} distributions for {fields.Slots.Count} fields.", nameof(values));
        Stage = stage;
        Label = label;
        Version = version;
        Fields = fields;
        Values = values;
    }

    public StageRef Stage { get; }
    public string Label { get; }
    public TableVersion Version { get; }
    public FieldSchema Fields { get; }
    public IReadOnlyList<ParamDistribution> Values { get; }
    public bool IsRevisit { get; init; }
    /// <summary>Earlier tables a draw may replay (without revisits of their own).</summary>
    public IReadOnlyList<ParamTable> Revisits { get; init; } = [];
    /// <summary>0..1: the share of draws that replay one of <see cref="Revisits"/>.</summary>
    public double RevisitShare { get; init; }

    /// <summary>One episode's values, in field order, into <paramref name="values"/> (<c>Fields.Size</c> floats).</summary>
    public ParamDraw Draw(Rng rng, Span<float> values)
    {
        if (Revisits.Count > 0 && RevisitShare > 0 && rng.NextDouble() < RevisitShare)
        {
            var revisit = Revisits[Revisits.Count == 1 ? 0 : rng.NextInt(Revisits.Count)];
            revisit.DrawValues(rng, values);
            return new ParamDraw(revisit.Stage, Version, revisit.Label, true);
        }
        DrawValues(rng, values);
        return new ParamDraw(Stage, Version, Label, IsRevisit);
    }

    void DrawValues(Rng rng, Span<float> values)
    {
        var slots = Fields.Slots;
        for (int i = 0; i < slots.Count; i++)
        {
            var slot = slots[i];
            if (slot.Offset + slot.Size > values.Length)
                throw new ArgumentException($"A draw writes {Fields.Size} values; the span holds {values.Length}.", nameof(values));
            Values[i].Draw(rng, values.Slice(slot.Offset, slot.Size));
        }
    }

    public ParamTable WithVersion(TableVersion version) =>
        new(Stage, Label, version, Fields, Values) { IsRevisit = IsRevisit, Revisits = Revisits, RevisitShare = RevisitShare };

    public void Write(StateWriter w)
    {
        ArgumentNullException.ThrowIfNull(w);
        w.Ints("table", [Stage.Index, Version.ToWire(), IsRevisit ? 1 : 0]);
        w.Text("label", Label);
        w.Text("fields", string.Join('\n', FieldNames(Fields)));
        for (int i = 0; i < Values.Count; i++)
        {
            var value = w.Child(ValueName(i));
            value.Text("kind", Values[i].Kind.Id);
            Values[i].Write(value);
        }
        if (Revisits.Count == 0) return;
        w.Doubles(RevisitShareKey, [RevisitShare]);
        w.Ints(RevisitsKey, [Revisits.Count]);
        for (int i = 0; i < Revisits.Count; i++) Revisits[i].Write(w.Child(RevisitName(i)));
    }

    /// <summary>Kinds resolve through <c>Catalog&lt;ParamDistributionKind&gt;</c> (a file boundary).</summary>
    public static ParamTable Read(StateReader r, FieldSchema fields, DiagnosticList diagnostics) =>
        Read(r, fields, diagnostics, static id => Catalog<ParamDistributionKind>.TryGet(id, out var kind) ? kind : null);

    /// <summary>Throws a <see cref="DiagnosticException"/> (also written to <paramref name="diagnostics"/>) when the table cannot be read.</summary>
    internal static ParamTable Read(StateReader r, FieldSchema fields, DiagnosticList diagnostics, Func<string, ParamDistributionKind?> kinds)
    {
        ArgumentNullException.ThrowIfNull(r);
        ArgumentNullException.ThrowIfNull(fields);
        ArgumentNullException.ThrowIfNull(diagnostics);
        var head = r.Ints("table");
        if (head.Length != 3) diagnostics.Error(StateReader.SizeMismatch, "table", "The table header is missing or damaged.");
        string label = r.Text("label");
        string saved = string.Join('\n', FieldNames(fields));
        if (r.Text("fields") != saved)
            diagnostics.Error(FieldsDiffer, "fields", $"Saved for fields [{r.Text("fields").Replace('\n', ',')}]; read with [{saved.Replace('\n', ',')}].");
        if (diagnostics.HasErrors) throw new DiagnosticException(diagnostics);

        var values = new ParamDistribution[fields.Slots.Count];
        for (int i = 0; i < values.Length; i++)
        {
            var slot = fields.Slots[i];
            var value = r.Child(ValueName(i));
            string id = value.Text("kind");
            if (kinds(id) is not { } kind)
                diagnostics.Error(CatalogCodes.UnknownId, slot.Name, $"No parameter distribution kind '{id}'.");
            else if (!kind.Accepts(slot))
                diagnostics.Error(FieldsDiffer, slot.Name, $"A '{id}' distribution cannot draw the {slot.Kind.Id} field '{slot.Name}'.");
            else values[i] = kind.Read(value, slot, diagnostics);
        }
        if (diagnostics.HasErrors) throw new DiagnosticException(diagnostics);
        var revisits = new ParamTable[r.Has(RevisitsKey) && r.Ints(RevisitsKey) is [var count] ? count : 0];
        for (int i = 0; i < revisits.Length; i++) revisits[i] = Read(r.Child(RevisitName(i)), fields, diagnostics, kinds);
        double share = revisits.Length > 0 ? r.Doubles(RevisitShareKey)[0] : 0;
        if (r.Diagnostics.HasErrors) throw new DiagnosticException(r.Diagnostics);
        return new ParamTable(new StageRef(head[0]), label, TableVersion.FromWire(head[1]), fields, values)
        {
            IsRevisit = head[2] != 0, Revisits = revisits, RevisitShare = share,
        };
    }

    const string RevisitsKey = "revisits", RevisitShareKey = "revisit_share";

    static string RevisitName(int index) => "revisit_" + index.ToString(System.Globalization.CultureInfo.InvariantCulture);

    static IEnumerable<string> FieldNames(FieldSchema fields)
    {
        foreach (var slot in fields.Slots) yield return slot.Name;
    }

    static string ValueName(int index) => "value_" + index.ToString(System.Globalization.CultureInfo.InvariantCulture);
}
