using System;
using System.Collections.Generic;
using GodotRL.Discovery;

namespace GodotRL.Tools;

/// <summary>
/// How one built-in result record crosses to the editor, whose widget for it reads the same field names. Closed to outside code: a
/// result record of your own has its own C# view instead.
/// </summary>
public abstract class ResultKind : Descriptor
{
    internal abstract Type ResultType { get; }

    /// <summary>The record's fields as strings, numbers, bools, float arrays, byte arrays (pixels), lists and dictionaries of these.</summary>
    internal abstract Dictionary<string, object> FieldsOf(Result result, ResultTree tree);
}

public abstract class ResultKind<TResult> : ResultKind where TResult : Result
{
    internal sealed override Type ResultType => typeof(TResult);
    internal sealed override Dictionary<string, object> FieldsOf(Result result, ResultTree tree) => Fields((TResult)result, tree);
    internal abstract Dictionary<string, object> Fields(TResult result, ResultTree tree);
}
