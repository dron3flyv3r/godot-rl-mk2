using System;
using GodotRL.Curriculum;
using GodotRL.Diagnostics;
using GodotRL.Fields;
using GodotRL.State;

namespace GodotRL.Distributed.Sync;

/// <summary>
/// Carries a curriculum's <see cref="ParamTable"/> (its stage, version, distributions and revisits). A table is read
/// with the parameter fields of the receiving side, which runs the same scene: tables saved for other fields do not
/// read (<see cref="ParamTable.FieldsDiffer"/>).
/// </summary>
public sealed class ParamTableCodec : StateBlobCodec<ParamTable>
{
    readonly FieldSchema _fields;

    public ParamTableCodec(FieldSchema fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        _fields = fields;
    }

    protected override void Save(StateWriter w, ParamTable value)
    {
        ArgumentNullException.ThrowIfNull(value);
        value.Write(w);
    }

    protected override ParamTable Load(StateReader r) => ParamTable.Read(r, _fields, new DiagnosticList());
}
