using System;
using System.Collections.Generic;
using System.Linq;
using GodotRL.Discovery;

namespace GodotRL.Tools;

/// <summary>
/// A result as plain data for the editor: nested dictionaries whose <see cref="Keys.Kind"/> names a <see cref="ResultKind"/>. What
/// must stay in C# (a table whose rows can be clicked, an own result with an own view) is in <see cref="Held"/>, and its place in the
/// tree carries the index as <see cref="Keys.Held"/>. Showing a result builds it, on the tool's thread: a cell function that throws is the tool's failure.
/// </summary>
public sealed class ResultTree
{
    [GdMirror("res://addons/godot_rl/editor/tools/results/result_tree.gd", Member = "RLKeys")]
    public static class Keys
    {
        /// <summary>The kind of a place an own C# view fills.</summary>
        public const string Own = "own";
        public const string Kind = "kind", Held = "held";
    }

    readonly List<Result> _held = [];

    ResultTree(Result result)
    {
        Result = result;
        Root = Node(result);
    }

    public Result Result { get; }

    public Dictionary<string, object> Root { get; }
    public IReadOnlyList<Result> Held => _held;

    public static ResultTree Of(Result result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return new ResultTree(result);
    }

    internal Dictionary<string, object> Node(Result result)
    {
        var kind = Catalog<ResultKind>.All.FirstOrDefault(k => k.ResultType.IsInstanceOfType(result));
        if (kind is null) return new() { [Keys.Kind] = Keys.Own, [Keys.Held] = Hold(result) };
        var node = kind.FieldsOf(result, this);
        node[Keys.Kind] = kind.Id;
        return node;
    }

    internal List<object> Nodes(IEnumerable<Result> results) => [.. results.Select(Node)];

    internal long Hold(Result result)
    {
        _held.Add(result);
        return _held.Count - 1;
    }
}
