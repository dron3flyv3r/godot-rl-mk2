using System;
using GodotRL.Diagnostics;
using GodotRL.Models;
using GodotRL.State;

namespace GodotRL.Training;

/// <summary>The policy of a session, live or detached: snapshot, export, signature.</summary>
public sealed class TrainedPolicy
{
    ITrainer? _trainer;
    ModelFile? _model;
    PolicySnapshot? _snapshot;
    PolicySignature _signature;

    internal TrainedPolicy(ITrainer trainer)
    {
        _trainer = trainer;
        _signature = trainer.Signature;
    }

    public PolicySignature Signature => _trainer?.Signature ?? _signature;
    public bool IsDetached => _trainer is null;
    public PolicySnapshot Snapshot() => _trainer?.Snapshot() ?? _snapshot!;

    /// <summary>A detached policy holds its final model only.</summary>
    public ModelFile Export(ModelLevel level = ModelLevel.Final) =>
        _trainer?.Export(level)
        ?? (level == ModelLevel.Final ? _model! : throw new InvalidOperationException("A detached policy keeps its final model only."));

    /// <summary>Exports and writes the model file.</summary>
    public void Export(string path) => Export().Write(path);

    /// <summary>Exports, runs <see cref="ModelExport.Verify"/>, keeps model and snapshot; the trainer may then be disposed.</summary>
    public void Detach()
    {
        if (_trainer is not { } trainer) return;
        var model = trainer.Export(ModelLevel.Final);
        if (trainer.Get<Policies.PolicyModel>() is { } policy)
        {
            var report = ModelExport.Verify(model, policy, TrainingSession.VerifyRows);
            if (!report.Passed) throw new DiagnosticException(report.Diagnostics);
        }
        _model = model;
        _snapshot = trainer.Snapshot();
        _signature = trainer.Signature;
        _trainer = null;
    }
}
