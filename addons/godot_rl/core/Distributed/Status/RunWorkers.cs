using System.Text.Json;
using GodotRL.Discovery;
using GodotRL.Distributed.Layout;
using GodotRL.Distributed.Messages;
using GodotRL.Distributed.Sync;
using GodotRL.Training;
using GodotRL.Training.Session;

namespace GodotRL.Distributed.Status;

/// <summary>
/// The <c>workers</c> section of a multi-process run (run.json and the live status), from a <see cref="LearnerStatus"/>:
/// the layout and where it came from, what the copy-isolation check found, how steps sync, the current round, every
/// worker's row and, while calibrating, the trials (a failed one with its reason). Read in GDScript by
/// <c>rl_run_workers.gd</c>; a value that is unknown is left out.
/// </summary>
public sealed class RunWorkers(LearnerStatus status) : TrainingCallback, IRunSection
{
    public const string Section = "workers";
    public static readonly RunSectionKey SectionKey = new(Section);

    /// <summary>The keys of the <c>workers</c> section and of its rows.</summary>
    [GdMirror("res://addons/godot_rl/runtime/training/sections/rl_run_workers.gd", Member = "RLKeys")]
    public static class Keys
    {
        public const string Section = RunWorkers.Section, Workers = "workers", Copies = "copies", Agents = "agents", Origin = "origin",
            CalibratedAt = "calibrated_at", Speedup = "speedup", CappedAt = "capped_at", UncappedSpeedup = "uncapped_speedup", NextWorkers = "next_workers",
            NextCopies = "next_copies",
            Sync = "sync", MaxLag = "max_lag", Round = "round", FragmentsIn = "fragments_in", FragmentsExpected = "fragments_expected",
            Version = "version", Updating = "updating", PreviewPaused = "preview_paused", Dropped = "dropped",
            Reproducible = "reproducible", NotReproducible = "not_reproducible", Rows = "rows", Id = "id", Phase = "phase",
            StepsPerSecond = "steps_per_second", Restarts = "restarts", MaxRestarts = "max_restarts", Calibration = "calibration",
            Trial = "trial", Trials = "trials", Elapsed = "elapsed", Results = "results", Measuring = "measuring";
        public const string Isolation = "isolation";
        public const string IsolationReason = "isolation_reason";
        public const string Failure = "failure";
        public const string UpdateSeconds = "update_seconds";
    }

    public RunSectionKey Key => SectionKey;

    public void Write(Utf8JsonWriter json)
    {
        if (status.Layout is { } layout)
        {
            json.WriteNumber(Keys.Workers, layout.Workers);
            json.WriteNumber(Keys.Copies, layout.CopiesPerWorker);
        }
        json.WriteNumber(Keys.Agents, status.Agents);
        json.WriteString(Keys.Origin, RunFolder.IdOf(status.Origin));
        if (status.CalibratedAt is { } at) json.WriteNumber(Keys.CalibratedAt, at.ToUnixTimeSeconds());
        if (status.Speedup > 0) json.WriteNumber(Keys.Speedup, status.Speedup);
        if (status.CappedAtWorkers is { } capped)
        {
            json.WriteNumber(Keys.CappedAt, capped);
            json.WriteNumber(Keys.UncappedSpeedup, status.UncappedSpeedup);
            if (status.NextLayout is { } next)
            {
                json.WriteNumber(Keys.NextWorkers, next.Workers);
                json.WriteNumber(Keys.NextCopies, next.CopiesPerWorker);
            }
        }
        json.WriteString(Keys.Isolation, RunFolder.IdOf(status.Isolation.State));
        if (status.Isolation.Reason.Length > 0) json.WriteString(Keys.IsolationReason, status.Isolation.Reason);
        json.WriteString(Keys.Sync, RunFolder.IdOf(status.Sync));
        json.WriteNumber(Keys.MaxLag, status.MaxPolicyLag);
        json.WriteNumber(Keys.Round, status.Round);
        json.WriteNumber(Keys.FragmentsIn, status.FragmentsIn);
        json.WriteNumber(Keys.FragmentsExpected, status.FragmentsExpected);
        json.WriteNumber(Keys.Version, status.Version);
        json.WriteBoolean(Keys.Updating, status.Updating);
        if (status.UpdateSeconds is { } updateSeconds) json.WriteNumber(Keys.UpdateSeconds, updateSeconds);
        json.WriteBoolean(Keys.PreviewPaused, status.PreviewPaused);
        json.WriteNumber(Keys.Dropped, status.DroppedFragments);
        json.WriteBoolean(Keys.Reproducible, status.Reproducible);
        if (status.NotReproducibleReason is { } reason) json.WriteString(Keys.NotReproducible, reason);
        json.WriteStartArray(Keys.Rows);
        foreach (var worker in status.Workers)
        {
            json.WriteStartObject();
            json.WriteNumber(Keys.Id, worker.Id);
            json.WriteNumber(Keys.Copies, worker.Copies);
            json.WriteString(Keys.Phase, RunFolder.IdOf(worker.Phase));
            json.WriteNumber(Keys.StepsPerSecond, worker.StepsPerSecond);
            json.WriteNumber(Keys.Version, worker.Version);
            json.WriteNumber(Keys.Restarts, worker.Restarts);
            json.WriteNumber(Keys.MaxRestarts, worker.MaxRestarts);
            json.WriteEndObject();
        }
        json.WriteEndArray();
        if (status.Calibration is { } calibration) WriteCalibration(json, calibration);
    }

    static void WriteCalibration(Utf8JsonWriter json, CalibrationStatus calibration)
    {
        json.WriteStartObject(Keys.Calibration);
        json.WriteNumber(Keys.Trial, calibration.Trial);
        json.WriteNumber(Keys.Trials, calibration.Trials);
        json.WriteNumber(Keys.Elapsed, calibration.ElapsedSeconds);
        json.WriteStartArray(Keys.Results);
        foreach (var trial in calibration.Results)
        {
            json.WriteStartObject();
            json.WriteNumber(Keys.Workers, trial.Layout.Workers);
            json.WriteNumber(Keys.Copies, trial.Layout.CopiesPerWorker);
            json.WriteNumber(Keys.StepsPerSecond, trial.StepsPerSecond);
            json.WriteNumber(Keys.Speedup, trial.Speedup);
            if (trial.Failure is { } failure) json.WriteString(Keys.Failure, failure);
            json.WriteEndObject();
        }
        json.WriteEndArray();
        if (calibration.Measuring is { } measuring)
        {
            json.WriteStartObject(Keys.Measuring);
            json.WriteNumber(Keys.Workers, measuring.Workers);
            json.WriteNumber(Keys.Copies, measuring.CopiesPerWorker);
            json.WriteEndObject();
        }
        json.WriteEndObject();
    }
}
