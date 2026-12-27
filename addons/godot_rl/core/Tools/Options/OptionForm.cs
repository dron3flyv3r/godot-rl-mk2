using System;
using System.Collections.Generic;
using System.Linq.Expressions;

namespace GodotRL.Tools;

/// <summary>The options of one open tool as its page shows them, for <see cref="RLTool.Arrange"/>.</summary>
public sealed class OptionForm
{
    readonly HashSet<string> _hidden = [];

    internal OptionForm() { }

    /// <summary>The names of the options left out.</summary>
    internal IReadOnlySet<string> Hidden => _hidden;

    /// <summary>Leaves out an option (<c>() =&gt; PictureMethod</c>) that means nothing for these inputs. It keeps its value, and may be without one.</summary>
    public void Hide<TValue>(Expression<Func<TValue>> option) => _hidden.Add(OptionExpression.NameOf(option));
}
