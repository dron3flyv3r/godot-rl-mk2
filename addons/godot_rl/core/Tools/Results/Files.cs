using System.Collections.Generic;

namespace GodotRL.Tools;

public sealed record WrittenFile(string Name, string About, long Bytes);

/// <summary>What an action wrote.</summary>
public sealed record Files(string Folder, IReadOnlyList<WrittenFile> Items) : Result;
