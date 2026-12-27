using GodotRL.Diagnostics;

namespace GodotRL.Tools;

public static class ExplainingCodes
{
    public static readonly DiagnosticCode MethodThrew = new("explain.method_threw", Severity.Error,
        "A method that explains actions stopped with an error; the message holds it, with the file and line when they are known.",
        "Fix the error in the method's code and build, or choose another method on the tool's page.");
    public static readonly DiagnosticCode BadExplanation = new("explain.bad_explanation", Severity.Error,
        "A method that explains actions gave something else than one finite number for each value of the input.",
        "In the method's Explain, return an array as long as request.Range.Count without NaN or infinity, or choose another method on the tool's page.");
    public static readonly DiagnosticCode ModelNotFinite = new("explain.model_not_finite", Severity.Error,
        "The model's action for a recorded step is no number (NaN) or infinite, so there is nothing to explain.",
        "The training of this model broke down. Choose an earlier version of the model, or train again with a lower learning rate.");
}
