using System;
using System.Collections.Generic;
using System.Linq;
using GodotRL.Diagnostics;
using GodotRL.Observations;
using GodotRL.Tensors;

namespace GodotRL.Tools;

/// <summary>
/// Asks a method for an explanation and checks the answer. A method may be anybody's, so a mistake in one names the method and, when it threw, its own
/// file and line, not the tool that asked.
/// </summary>
internal static class CheckedMethod
{
    /// <summary>One array for each of <paramref name="inputs"/>.</summary>
    public static IReadOnlyList<float[]> Explain(AttributionMethod method, AttributionRequest request, IReadOnlyList<ObservationKey> inputs)
    {
        var answers = Ask(method, () => method.ExplainEach(request, inputs));
        if (answers is null || answers.Count != inputs.Count) throw Bad(method, $"{answers?.Count.ToString() ?? "nothing"} for {inputs.Count} inputs");
        for (int i = 0; i < inputs.Count; i++) Check(method, request, inputs[i], answers[i]);
        return answers;
    }

    public static string AboutBrightSpots(AttributionMethod method, string action) => Ask(method, () => method.AboutBrightSpots(action));

    static T Ask<T>(AttributionMethod method, Func<T> question)
    {
        try { return question(); }
        catch (Exception e) when (e is not (OperationCanceledException or DiagnosticException))
        {
            var failure = ToolFailure.Of(e, method.GetType(), method.Id, ExplainingCodes.MethodThrew);
            throw DiagnosticException.Of(ExplainingCodes.MethodThrew, failure.Problems[0].Path, $"'{method.Label}' failed: {failure.Reason}");
        }
    }

    static void Check(AttributionMethod method, AttributionRequest request, ObservationKey input, float[]? values)
    {
        int size = request.For(input).Range.Count;
        if (values is null) throw Bad(method, $"nothing (null) for '{input.Name}'");
        if (values.Length != size)
            throw Bad(method, $"{values.Length} {(values.Length == 1 ? "number" : "numbers")} for '{input.Name}'; it must give {size}, one for each value");
        int bad = Array.FindIndex(values, value => !float.IsFinite(value));
        if (bad < 0) return;
        RequireAnAnswerOfTheModel(request);
        throw Bad(method, $"{(float.IsNaN(values[bad]) ? "no number (NaN)" : "infinity")} for value {bad} of '{input.Name}'; every value needs a finite number");
    }

    static void RequireAnAnswerOfTheModel(AttributionRequest request)
    {
        using var noGrad = Autograd.NoGrad();
        if (request.Run(request.Observation).ToArray().Concat(request.Run(request.Baseline).ToArray()).All(float.IsFinite)) return;
        throw DiagnosticException.Of(ExplainingCodes.ModelNotFinite, request.Output.Model.Path, "The model gives no finite number for this action, so there is nothing to explain.");
    }

    static DiagnosticException Bad(AttributionMethod method, string gave) =>
        DiagnosticException.Of(ExplainingCodes.BadExplanation, method.Id, $"'{method.Label}' gave {gave}.");
}
