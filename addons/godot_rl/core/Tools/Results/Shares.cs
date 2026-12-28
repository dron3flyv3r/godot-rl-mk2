using System.Collections.Generic;

namespace GodotRL.Tools;

/// <summary>A part of a whole: what it is, and how many there are.</summary>
public sealed record SharePart(string Name, int Count, TextTone Tone = TextTone.Normal);

/// <summary>One whole and its parts.</summary>
public sealed record ShareRow(string Label, IReadOnlyList<SharePart> Parts);

/// <summary>A full bar for each row, divided by how many each part has ("45 success, 2 ended").</summary>
public sealed record Shares(IReadOnlyList<ShareRow> Rows) : Result;
