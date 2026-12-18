using System;
using System.Collections.Generic;
using Godot;
using GodotRL.Actions;
using GodotRL.Bridge;
using GodotRL.Curriculum;
using GodotRL.Data;
using GodotRL.Diagnostics;
using GodotRL.Keys;
using GodotRL.Models;
using GodotRL.Observations;
using GodotRL.Policies;
using GodotRL.Training;

namespace GodotRL.Academy;

/// <summary>
/// A learner's preview (<see cref="SceneDrive.Preview"/>): the behavior's agents act with the newest weights, exported
/// into an inference policy of their own, and nothing they do reaches the trainer (the learner trains only on workers'
/// steps, so the preview can never change the run). It exports again after each update, on the main thread and never
/// while an update runs: during an update the agents keep acting with the weights before it. Before the first export
/// their actions are zero. While the scene is paused for an update (<c>RLMultiProcess</c> Preview During Update = Pause)
/// the agents skip deciding: nothing moves, so there is nothing to compute, and they carry on from where they were when
/// the scene resumes.
/// </summary>
internal sealed class PreviewSink : IAgentSink
{
    public static readonly DiagnosticCode ExportFailed = new("multiprocess.preview_export_failed", Severity.Warning,
        "The learner's preview could not load the newest weights, so its agents keep acting with older ones; training is not affected.",
        "This points at a bug in GodotRL or in an extension, not in your game: report it with the full message.");

    readonly TrainingSession _session;
    readonly ObservationSpec _observation;
    readonly ActionLayout _layout;
    readonly List<bool> _continues = new();
    DecisionBatch _batch;
    int _capacity;
    PolicyDecider? _decider;
    ITrainer? _exportedFrom;
    int _exportedVersion = -1;

    public PreviewSink(TrainingSession session, ObservationSpec observation)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(observation);
        _session = session;
        _observation = observation;
        _layout = (session.Trainer?.Get<PolicyModel>() ?? throw new ArgumentException("The session has no trainer.", nameof(session))).Actions;
        Shape = AgentShape.Of(observation, _layout);
        _batch = NewBatch(_capacity = 8);
    }

    public AgentShape Shape { get; }

    public void StepClosed(int agent, float reward, StepOutcome outcome, ReadOnlySpan<float> finalObservation) =>
        SetContinues(agent, outcome == StepOutcome.Continued);

    public void ClosePhaseDone() { }

    public void EpisodeEnded(in EpisodeSummary episode) { }

    public void Record(Metric metric, float value, TableVersion version) { }

    public void Departed(int agent) => SetContinues(agent, false);

    public void Decide(DecisionRows rows)
    {
        if (_session.IsUpdating && SceneIsPaused())
        {
            rows.Actions.Clear();
            return;
        }
        Refresh();
        if (_decider is null)
        {
            rows.Actions.Clear();
            return;
        }
        if (rows.Count > _capacity) _batch = NewBatch(_capacity = Math.Max(rows.Count, _capacity * 2));
        var table = _batch.Rows;
        table.Count = rows.Count;
        for (int row = 0; row < rows.Count; row++)
        {
            int agent = rows.AgentAt(row);
            table.At(Std.Columns.Agent, row) = agent;
            rows.Observation(row).CopyTo(table.Row(Std.Columns.Observation, row));
            if (_layout.MaskSize > 0) rows.Mask(row).CopyTo(table.Row(Std.Columns.Mask, row));
            table.At(Std.Columns.Start, row) = (byte)(Continues(agent) ? 0 : 1);
            SetContinues(agent, false);
        }
        _decider.Decide(_batch);
        table.Column(Std.Columns.Action).CopyTo(rows.Actions);
    }

    static bool SceneIsPaused() => Engine.GetMainLoop() is SceneTree { Paused: true };

    /// <summary>A new export when the trainer holds a version the preview has not loaded and no update is running.</summary>
    void Refresh()
    {
        if (_session.Trainer is not { } trainer || _session.IsUpdating) return;
        if (ReferenceEquals(trainer, _exportedFrom) && trainer.UpdateCount == _exportedVersion) return;
        _exportedFrom = trainer;
        _exportedVersion = trainer.UpdateCount;
        try
        {
            _decider = new PolicyDecider(Inference.Policy.From(trainer.Export(ModelLevel.Final), new DiagnosticList()));
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            RLLog.WarnOnce(ExportFailed, $"The preview of '{_session.Behavior}' keeps its older weights: {e.Message}", _session.Behavior);
        }
    }

    /// <summary>Whether the agent's next decision continues its episode (a continued step closed since its last one).</summary>
    bool Continues(int agent) => agent < _continues.Count && _continues[agent];

    void SetContinues(int agent, bool continues)
    {
        while (_continues.Count <= agent) _continues.Add(false);
        _continues[agent] = continues;
    }

    DecisionBatch NewBatch(int agents) => new(DecisionBatch.SpecFor(_observation, _layout), agents);
}
