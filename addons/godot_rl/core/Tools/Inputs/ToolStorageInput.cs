using System.Collections.Generic;
using System.IO;

namespace GodotRL.Tools;

/// <summary>A service: what the tool saved for the page's run or model.</summary>
public sealed class ToolStorageInput : ToolInputKind<ToolStorage>
{
    static readonly ToolCandidate Storage = new("storage", "Storage");

    public override string Id => "storage";
    public override string Label => "Storage";
    public override bool HasPicker => false;
    public override bool IsShared => false;

    public override IReadOnlyList<ToolCandidate> Candidates(ToolSubject subject) => StoragePlace.Of(subject) is null ? [] : [Storage];

    public override string NoneReason(ToolSubject subject) => "There is no run folder to keep what this tool saves in.";

    /// <summary>The place: the storage reads its files when it is asked, so it is never out of date.</summary>
    public override string Stamp(ToolCandidate candidate, ToolSubject subject) => StoragePlace.Of(subject) ?? "";

    public override ToolStorage Load(ToolCandidate candidate, ToolLoadContext context) =>
        new(Path.Combine(StoragePlace.Of(context.Subject)!, context.ToolId), context.Diagnostics);
}
