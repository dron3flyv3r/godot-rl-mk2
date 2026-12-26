using System.Threading;
using GodotRL.Diagnostics;

namespace GodotRL.Tools;

/// <summary>What loading an input may use.</summary>
public sealed record ToolLoadContext(string ToolId, ToolSubject Subject, DiagnosticList Diagnostics, CancellationToken Cancellation);
