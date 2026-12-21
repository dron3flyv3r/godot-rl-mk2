using System;
using System.Collections.Generic;
using Godot;
using GodotRL.Bridge;
using GodotRL.Curriculum;
using GodotRL.Diagnostics;
using GodotRL.Discovery;
using GodotRL.Fields;
using GodotRL.Keys;
using GodotRL.State;
using Wire = GodotRL.Bridge.RLContract.CurriculumData;

namespace GodotRL.Academy;

/// <summary>
/// Reads an <c>RLCurriculum</c> resource's plain description (<see cref="RLContract.CurriculumData"/>) into a
/// <see cref="LessonPlan"/> over its fields. Each value's arguments go through the kind the catalog has under the
/// value's kind id (<see cref="ParamDistributionKind.Read"/>), so an outside kind needs nothing here. Whether a value
/// fits its field is <see cref="LessonTable.Resolve"/>'s to check. Once per run.
/// </summary>
internal static class CurriculumCodec
{
    internal sealed record Description(LessonPlan Plan, FieldSchema Fields, float[] Declared, bool SaveAtCompletion);

    /// <summary>
    /// The plan with what the resource found wrong in <paramref name="diagnostics"/>; null when it has no fields to
    /// draw (no parameter script, or one that cannot be read).
    /// </summary>
    public static Description? Read(Resource curriculum, DiagnosticList diagnostics)
    {
        ArgumentNullException.ThrowIfNull(curriculum);
        if (!curriculum.HasMethod(Wire.Method))
        {
            diagnostics.Error(CurriculumCodes.BadValue, "curriculum", $"{curriculum.ResourcePath} is not an RLCurriculum.");
            return null;
        }
        var data = curriculum.Call(Wire.Method).AsGodotDictionary();
        var problems = new DiagnosticList();
        foreach (var problem in data[Wire.Problems].AsGodotArray())
            problems.Add(ProblemOf(problem.AsGodotDictionary()));
        var fields = FieldsOf(data[Wire.Fields].AsGodotArray(), problems);
        var declared = data[Wire.Declared].AsFloat32Array();
        var plan = new LessonPlan(
            LessonOf(data[Wire.Base].AsGodotDictionary(), fields, problems.Under("base")),
            LessonsOf(data[Wire.Lessons].AsGodotArray(), fields, problems),
            data[Wire.RevisitShare].AsDouble());
        diagnostics.AddRange(problems);
        if (problems.HasErrors && fields.Slots.Count == 0) return null;
        return new Description(plan, fields, declared.Length == fields.Size ? declared : new float[fields.Size],
            data[Wire.SaveAtCompletion].AsBool());
    }

    static List<Lesson> LessonsOf(Godot.Collections.Array lessons, FieldSchema fields, DiagnosticList problems)
    {
        var result = new List<Lesson>(lessons.Count);
        for (int i = 0; i < lessons.Count; i++)
            result.Add(LessonOf(lessons[i].AsGodotDictionary(), fields, problems.Under("lessons." + i)));
        return result;
    }

    static Lesson LessonOf(Godot.Collections.Dictionary lesson, FieldSchema fields, DiagnosticList problems)
    {
        var values = new Dictionary<string, ParamDistribution>();
        if (lesson.TryGetValue(Wire.LessonKeys.Values, out var listed))
            foreach (var value in listed.AsGodotArray())
            {
                var described = value.AsGodotDictionary();
                string field = described[Wire.ValueKeys.Field].AsString();
                values[field] = DistributionOf(described, fields.Find(field), problems)!;
            }
        LessonGoal? goal = lesson.TryGetValue(Wire.LessonKeys.Goal, out var g) ? GoalOf(g.AsGodotDictionary(), problems.Under("goal")) : null;
        return new Lesson(lesson.TryGetValue(Wire.LessonKeys.Name, out var name) ? name.AsString() : "", values, goal);
    }

    /// <summary>The arguments written as state blocks by their Variant type, read back by the kind for its field.</summary>
    static ParamDistribution? DistributionOf(Godot.Collections.Dictionary described, FieldSlot? slot, DiagnosticList problems)
    {
        string id = described[Wire.ValueKeys.Kind].AsString();
        if (slot is null || id.Length == 0) return null;
        if (!Catalog<ParamDistributionKind>.TryGet(id, out var kind))
        {
            problems.Error(CurriculumCodes.UnknownKind, slot.Name, $"{slot.Label}: there is no distribution kind '{id}'.");
            return null;
        }
        var w = new StateWriter();
        foreach (var (key, arg) in described[Wire.ValueKeys.Args].AsGodotDictionary())
        {
            string name = key.AsString();
            switch (arg.VariantType)
            {
                case Variant.Type.PackedFloat32Array: w.Floats(name, arg.AsFloat32Array()); break;
                case Variant.Type.PackedFloat64Array: w.Doubles(name, arg.AsFloat64Array()); break;
                case Variant.Type.PackedInt32Array: w.Ints(name, arg.AsInt32Array()); break;
                case Variant.Type.Int: w.Long(name, arg.AsInt64()); break;
                case Variant.Type.Float: w.Doubles(name, [arg.AsDouble()]); break;
                default: w.Text(name, arg.AsString()); break;
            }
        }
        var reader = StateReader.FromBytes(w.ToBytes(), new DiagnosticList());
        var read = kind.Read(reader, slot, new DiagnosticList());
        foreach (var missing in reader.Diagnostics.All)
            problems.Add(missing with { Path = slot.Name, Code = CurriculumCodes.BadValue });
        return read;
    }

    static LessonGoal GoalOf(Godot.Collections.Dictionary goal, DiagnosticList problems)
    {
        string metricName = goal[Wire.GoalKeys.Metric].AsString();
        Metric? metric = null;
        if (metricName.Length > 0)
        {
            try
            {
                metric = metricName.StartsWith(Metric.GamePrefix, StringComparison.Ordinal)
                    ? Metric.Game(metricName[Metric.GamePrefix.Length..])
                    : new Metric(metricName, MetricGroup.Game);
            }
            catch (ArgumentException problem)
            {
                problems.Error(CurriculumCodes.BadGoal, "metric", problem.Message);
            }
        }
        return new LessonGoal((GoalMeasure)goal[Wire.GoalKeys.Measure].AsInt32(), goal[Wire.GoalKeys.Threshold].AsDouble(),
            (GoalCompare)goal[Wire.GoalKeys.Compare].AsInt32(), goal[Wire.GoalKeys.Window].AsInt32(),
            goal[Wire.GoalKeys.MinSteps].AsInt64(), metric);
    }

    /// <summary>The parameter fields as slots of the catalog's value kinds; discrete fields carry their choice values.</summary>
    static FieldSchema FieldsOf(Godot.Collections.Array described, DiagnosticList problems)
    {
        var slots = new List<FieldSlot>(described.Count);
        foreach (var item in described)
        {
            var field = item.AsGodotDictionary();
            string name = field[Wire.FieldKeys.Name].AsString(), kindId = field[Wire.FieldKeys.Kind].AsString();
            if (!Catalog<ValueKind>.TryGet(kindId, out var kind))
            {
                problems.Error(CurriculumCodes.UnknownKind, name, $"The parameter {name} has the value kind '{kindId}', which C# does not have.");
                continue;
            }
            int size = field[Wire.FieldKeys.Size].AsInt32();
            bool discrete = field[Wire.FieldKeys.Discrete].AsBool();
            int choices = field[Wire.FieldKeys.Choices].AsInt32();
            var space = discrete
                ? Space.Discrete(choices)
                : Space.Box((float)field[Wire.FieldKeys.Low].AsDouble(), (float)field[Wire.FieldKeys.High].AsDouble(), size);
            long[]? values = null;
            if (discrete)
            {
                values = field[Wire.FieldKeys.ChoiceValues].AsInt64Array();
                if (values.Length != choices) values = Indices(choices);
            }
            slots.Add(new FieldSlot(name, name, field[Wire.FieldKeys.Label].AsString(), kind, space, size, 0,
                discrete ? field[Wire.FieldKeys.Labels].AsStringArray() : null, values));
        }
        return FieldSchema.From(slots, problems);
    }

    static long[] Indices(int count)
    {
        var values = new long[count];
        for (int i = 0; i < count; i++) values[i] = i;
        return values;
    }

    static Diagnostic ProblemOf(Godot.Collections.Dictionary problem) => new(
        (Severity)problem[Wire.ProblemKeys.Severity].AsInt32(),
        DiagnosticCode.Named(problem[Wire.ProblemKeys.Code].AsString()),
        problem[Wire.ProblemKeys.Path].AsString(),
        problem[Wire.ProblemKeys.Message].AsString());
}
