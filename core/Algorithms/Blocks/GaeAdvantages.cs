using System;
using GodotRL.Data;
using GodotRL.Diagnostics;
using GodotRL.Keys;
using GodotRL.Training;

namespace GodotRL.Algorithms;

/// <summary>
/// Generalized advantage estimation over the step log, before its closed steps are cut into a store. Declares
/// <see cref="Std.Columns.Advantage"/>, <see cref="Std.Columns.Return"/> and its own <see cref="Bootstrap"/>; reads
/// the stored value head. Walks each agent's trajectory backwards through <see cref="StepLog.Next"/>: a terminated
/// step bootstraps from 0, a truncated one from <see cref="Bootstrap"/> (<c>V(final observation)</c>), a continued
/// one whose next step is still open from that open step's stored value.
/// </summary>
public sealed class GaeAdvantages
{
    public static readonly StepColumn<float> Bootstrap = new("bootstrap");

    public GaeAdvantages(AlgorithmSetup setup, float gamma, float lambda)
    {
        ArgumentNullException.ThrowIfNull(setup);
        var steps = setup.Steps;
        if (!steps.Has(Std.Heads.Value.Column))
            throw DiagnosticException.Of(LossGroup.MissingColumn, Std.Heads.Value.Column.Name,
                "GAE reads the stored value head; the policy has no stored 'value' head.");
        steps.Add(Std.Columns.Advantage);
        steps.Add(Std.Columns.Return);
        steps.Add(Bootstrap);
        Gamma = gamma;
        Lambda = lambda;
    }

    public float Gamma { get; }
    public float Lambda { get; }

    /// <summary>Bootstrap = V(final observation).</summary>
    public void OnTruncated(in TruncatedSteps steps)
    {
        var values = steps.Evaluate(Std.Heads.Value).Read();
        for (int i = 0; i < steps.Rows.Length; i++) steps.Table.At(Bootstrap, steps.Rows[i]) = values[i];
    }

    /// <summary>Writes Advantage and Return on every closed row of <paramref name="log"/>.</summary>
    public void Prepare(StepLog log)
    {
        ArgumentNullException.ThrowIfNull(log);
        var table = log.Steps;
        var values = table.Column(Std.Heads.Value.Column);
        var rewards = table.Column(Std.Columns.Reward);
        var outcomes = table.Column(Std.Columns.Outcome);
        var bootstraps = table.Column(Bootstrap);
        var advantages = table.Column(Std.Columns.Advantage);
        var returns = table.Column(Std.Columns.Return);
        for (int t = table.Count - 1; t >= 0; t--)
        {
            if (!log.IsClosed(t)) continue;
            float value = values[t], reward = rewards[t], advantage;
            switch (outcomes[t])
            {
                case StepOutcome.Terminated:
                    advantage = reward - value;
                    break;
                case StepOutcome.Truncated:
                    advantage = reward + Gamma * bootstraps[t] - value;
                    break;
                default:
                    int next = log.Next(t);
                    if (next < 0)
                        throw new InvalidOperationException($"Row {t} continued but its agent's next step is not in the log.");
                    float delta = reward + Gamma * values[next] - value;
                    advantage = delta + (log.IsClosed(next) ? Gamma * Lambda * advantages[next] : 0f);
                    break;
            }
            advantages[t] = advantage;
            returns[t] = advantage + value;
        }
    }

    /// <summary>
    /// <c>1 − Var(R − V) / Var(R)</c> of the stored value head against <c>Return</c> over the rows of
    /// <paramref name="steps"/>: how much of the returns the value estimates explain. 0 for fewer than two rows or
    /// returns without variance.
    /// </summary>
    public float ExplainedVariance(StepTable steps)
    {
        ArgumentNullException.ThrowIfNull(steps);
        var predicted = steps.Column(Std.Heads.Value.Column);
        var actual = steps.Column(Std.Columns.Return);
        int n = actual.Length;
        if (n < 2) return 0f;
        double sum = 0;
        foreach (float y in actual) sum += y;
        double meanY = (float)(sum / n), varY = 0;
        foreach (float y in actual) varY += (y - meanY) * (y - meanY);
        if (varY <= 1e-12) return 0f;
        double meanResidual = 0, residual = 0;
        for (int i = 0; i < n; i++) meanResidual += actual[i] - predicted[i];
        meanResidual /= n;
        for (int i = 0; i < n; i++)
        {
            double d = actual[i] - predicted[i] - meanResidual;
            residual += d * d;
        }
        return (float)(1.0 - residual / varY);
    }
}
