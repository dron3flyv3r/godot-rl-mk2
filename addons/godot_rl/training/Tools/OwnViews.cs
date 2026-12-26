using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GodotRL.Diagnostics;
using GodotRL.Discovery;

namespace GodotRL.Tools;

/// <summary>Every own view of the extension assemblies, by the tool or result it is made for: its type argument. Nothing registers them.</summary>
sealed class OwnViews
{
    static readonly ExtensionCache<OwnViews> Cache = new(() => new OwnViews(Catalog.ExtensionTypes(exportedOnly: false)));
    static readonly Type[] Bases = [typeof(RLToolView<>), typeof(RLResultView<>)];

    readonly Dictionary<Type, Type> _views = [];
    readonly List<(Type Subject, Diagnostic Problem)> _problems = [];

    internal OwnViews(IEnumerable<Type> types)
    {
        var found = from type in types
                    where type is { IsClass: true, IsAbstract: false, ContainsGenericParameters: false }
                    let subject = SubjectOf(type)
                    where subject is not null
                    orderby type.FullName
                    group type by subject;
        foreach (var views in found) Take(views.Key, views.Where(view => IsUsable(view, views.Key)).ToArray());
    }

    public static OwnViews Current => Cache.Value;

    public IEnumerable<Diagnostic> Problems => _problems.Select(p => p.Problem);

    public IEnumerable<Diagnostic> ProblemsOf(Type subject) => _problems.Where(p => p.Subject == subject).Select(p => p.Problem);

    /// <summary>The view of a tool or result class; a class without one has its base class's. Null when there is none.</summary>
    public Type? Of(Type subject)
    {
        for (var type = subject; type is not null; type = type.BaseType)
            if (_views.TryGetValue(type, out var view)) return view;
        return null;
    }

    /// <summary>A new view object. What its constructor throws comes through as it is.</summary>
    public static object Create(Type view) =>
        Activator.CreateInstance(view, BindingFlags.Instance | BindingFlags.Public | BindingFlags.DoNotWrapExceptions, null, null, null)!;

    void Take(Type subject, Type[] views)
    {
        if (views is [var only]) _views[subject] = only;
        else if (views.Length > 1)
            Report(subject, OwnViewCodes.TwoViews, subject.Name, $"{string.Join(" and ", views.Select(view => view.Name))} are both views of {subject.Name}; neither is used.");
    }

    bool IsUsable(Type view, Type subject)
    {
        string place = view.FullName ?? view.Name;
        if (!view.IsVisible) Report(subject, OwnViewCodes.NotPublic, place, $"{view.Name} is the view of {subject.Name}, but it is not public.");
        else if (view.GetConstructor(Type.EmptyTypes) is null) Report(subject, OwnViewCodes.NoConstructor, place, $"{view.Name} needs a public constructor without parameters.");
        else return true;
        return false;
    }

    void Report(Type subject, DiagnosticCode code, string path, string message) =>
        _problems.Add((subject, new Diagnostic(Severity.Error, code, path, message)));

    static Type? SubjectOf(Type type)
    {
        for (var at = type.BaseType; at is not null; at = at.BaseType)
            if (at.IsGenericType && Bases.Contains(at.GetGenericTypeDefinition())) return at.GetGenericArguments()[0];
        return null;
    }
}
