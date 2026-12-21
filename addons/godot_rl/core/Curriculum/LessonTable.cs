using System;
using System.Collections.Generic;
using System.Globalization;
using GodotRL.Diagnostics;
using GodotRL.Fields;
using GodotRL.State;

namespace GodotRL.Curriculum;

/// <summary>
/// One lesson resolved: every field's value with its origin, the goal, and the lesson's own ramps. The one place the
/// inheritance rule lives: a field's value is the latest of the lesson, the lessons before it and the base that sets
/// it, else its declared value. Run details and the editor read these tables; the lesson controller draws from them.
/// </summary>
public sealed class LessonTable
{
    LessonTable(StageRef stage, string name, LessonGoal? goal, FieldSchema fields, LessonValue[] values)
    {
        Stage = stage;
        Name = name;
        Goal = goal;
        Fields = fields;
        Values = values;
        foreach (var value in values)
            if (value is { Ramps: true, Value: IStageRamp ramp }) RampSteps = Math.Max(RampSteps, ramp.Steps);
    }

    /// <summary>The lesson; <see cref="StageRef.None"/> for a plan without lessons (the base alone).</summary>
    public StageRef Stage { get; }
    public string Name { get; }
    /// <summary>Null on the last lesson and without lessons.</summary>
    public LessonGoal? Goal { get; }
    public FieldSchema Fields { get; }
    /// <summary>One per field, in the schema's order.</summary>
    public IReadOnlyList<LessonValue> Values { get; }
    /// <summary>Steps until the lesson's own ramps reached their end; 0 without ramps.</summary>
    public long RampSteps { get; }

    /// <summary>"Narrow", or "Lesson 2" for an unnamed lesson; "" without lessons.</summary>
    public string Label => Stage.IsNone ? Name : Name.Length > 0 ? Name : "Lesson " + Stage.Index.ToString(CultureInfo.InvariantCulture);

    /// <summary>What a draw uses after <paramref name="stepsInStage"/> steps of this lesson: its own ramps evaluated there, other ramps at their end.</summary>
    public ParamDistribution[] DistributionsAt(long stepsInStage)
    {
        var result = new ParamDistribution[Values.Count];
        for (int i = 0; i < result.Length; i++)
            result[i] = Values[i].Value is IStageRamp ramp ? ramp.At(Values[i].Ramps ? stepsInStage : long.MaxValue) : Values[i].Value;
        return result;
    }

    /// <summary>The lesson played on its own: ramps at their end, no revisits.</summary>
    public ParamTable Played(TableVersion version) => new(Stage, Label, version, Fields, DistributionsAt(long.MaxValue));

    /// <summary>
    /// One table per lesson (or one <see cref="StageRef.None"/> table without lessons). <paramref name="declared"/>:
    /// the declared values as one flat row of <c>fields.Size</c> floats; null when there are none, so every field
    /// needs a value in the base or the first lesson. Values are checked by their kind against their field
    /// (<c>Read</c> of what they <c>Write</c>); problems go to <paramref name="diagnostics"/> and leave the list empty.
    /// </summary>
    public static IReadOnlyList<LessonTable> Resolve(LessonPlan plan, FieldSchema fields, float[]? declared, DiagnosticList diagnostics)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(fields);
        ArgumentNullException.ThrowIfNull(diagnostics);
        var problems = new DiagnosticList();
        if (declared is not null && declared.Length != fields.Size)
            throw new ArgumentException($"The declared row has {declared.Length} values; the fields need {fields.Size}.", nameof(declared));
        if (!(plan.RevisitShare >= 0 && plan.RevisitShare <= 0.5))
            problems.Error(CurriculumCodes.BadRevisitShare, "revisit_share", $"The revisit share must be between 0 and 0.5, not {plan.RevisitShare}.");

        var baseValues = Checked(plan.Base, fields, problems.Under("base"));
        var lessonValues = new Dictionary<FieldSlot, ParamDistribution>[plan.Lessons.Count];
        for (int i = 0; i < lessonValues.Length; i++)
        {
            string path = "lessons." + i.ToString(CultureInfo.InvariantCulture);
            lessonValues[i] = Checked(plan.Lessons[i], fields, problems.Under(path));
            if (i == lessonValues.Length - 1) continue;
            if (plan.Lessons[i].Goal is { } goal) goal.Check(path + ".goal", problems);
            else problems.Error(CurriculumCodes.MissingGoal, path, $"Lesson {i} has no goal; every lesson but the last needs one.");
        }

        var tables = new List<LessonTable>();
        int count = Math.Max(1, lessonValues.Length);
        for (int stage = 0; stage < count; stage++)
        {
            bool none = lessonValues.Length == 0;
            var lesson = none ? plan.Base : plan.Lessons[stage];
            var values = new LessonValue[fields.Slots.Count];
            for (int f = 0; f < values.Length; f++)
            {
                var slot = fields.Slots[f];
                values[f] = ValueOf(slot, stage, none, baseValues, lessonValues, declared, problems);
            }
            var goal = none || stage == lessonValues.Length - 1 ? null : lesson.Goal;
            tables.Add(new LessonTable(none ? StageRef.None : new StageRef(stage), lesson.Name, goal, fields, values));
        }
        diagnostics.AddRange(problems);
        return problems.HasErrors ? [] : tables;
    }

    static LessonValue ValueOf(FieldSlot slot, int stage, bool none, Dictionary<FieldSlot, ParamDistribution> baseValues,
                               Dictionary<FieldSlot, ParamDistribution>[] lessons, float[]? declared, DiagnosticList problems)
    {
        for (int k = none ? -1 : stage; k >= 0; k--)
            if (lessons[k].TryGetValue(slot, out var set))
                return new LessonValue(slot, set, k == stage ? ValueOrigin.OwnLesson : ValueOrigin.EarlierLesson, new StageRef(k),
                    set is IStageRamp && k == stage);
        if (baseValues.TryGetValue(slot, out var fromBase))
            return new LessonValue(slot, fromBase, ValueOrigin.Base, StageRef.None, fromBase is IStageRamp && stage == 0);
        if (declared is not null)
            return new LessonValue(slot, new ConstantParam(declared.AsSpan(slot.Offset, slot.Size).ToArray()), ValueOrigin.Declared, StageRef.None, false);
        if (stage == 0)
            problems.Error(CurriculumCodes.UnsetField, slot.Name, $"{slot.Label} has no value; set it in the base or the first lesson.");
        return new LessonValue(slot, new ConstantParam(new float[slot.Size]), ValueOrigin.Declared, StageRef.None, false);
    }

    /// <summary>The lesson's values by field, each checked by its kind against its field.</summary>
    static Dictionary<FieldSlot, ParamDistribution> Checked(Lesson lesson, FieldSchema fields, DiagnosticList problems)
    {
        var result = new Dictionary<FieldSlot, ParamDistribution>();
        foreach (var (name, value) in lesson.Values)
        {
            if (fields.Find(name) is not { } slot)
            {
                problems.Error(CurriculumCodes.UnknownField, name, $"There is no parameter '{name}'.");
                continue;
            }
            if (value is null)
            {
                problems.Error(CurriculumCodes.BadValue, name, $"{slot.Label} is set to nothing.");
                continue;
            }
            if (!value.Kind.Accepts(slot))
            {
                problems.Error(CurriculumCodes.BadValue, name, $"A '{value.Kind.Id}' value cannot draw the {slot.Kind.Id} field {slot.Label}.");
                continue;
            }
            result[slot] = Reread(value, slot, problems);
        }
        return result;
    }

    /// <summary>The value as its kind reads it back for <paramref name="slot"/>: checked, and shaped for the field (whole numbers).</summary>
    static ParamDistribution Reread(ParamDistribution value, FieldSlot slot, DiagnosticList problems)
    {
        var writer = new StateWriter();
        value.Write(writer);
        var reader = StateReader.FromBytes(writer.ToBytes(), new DiagnosticList());
        var read = value.Kind.Read(reader, slot, problems);
        problems.AddRange(reader.Diagnostics);
        return read;
    }
}
