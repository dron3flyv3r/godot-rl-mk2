using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using GodotRL.Devices;
using GodotRL.Diagnostics;
using GodotRL.Seeding;
using GodotRL.State;
using GodotRL.Tensors;

namespace GodotRL.NN;

/// <summary>Called with a module's output after its forward pass (activation probes).</summary>
public delegate void ForwardHook(string path, Module module, Tensor output);

/// <summary>
/// Base of trainable code. Parameters are allocated with <see cref="Param"/> from static
/// <see cref="ParamSpec"/>s; children are readonly fields (key: field name in snake_case) or
/// <see cref="ModuleList{T}"/>/<see cref="ModuleDict{T}"/> entries. Saved as its named tensors.
/// </summary>
public abstract class Module : IStateful
{
    public static readonly DiagnosticCode MutableChild = new("nn.mutable_child", Severity.Warning,
        "A network module keeps a child module in a field that is not readonly.",
        "Make the field readonly (or a get-only property) (in code that extends GodotRL).");
    public static readonly DiagnosticCode StructureMismatch = new("nn.structure_mismatch", Severity.Error,
        "Two modules that should match (for example a network and its copy) have different parts.",
        "This points at a bug in GodotRL or in an extension, not in your game: report it with the full message.");

    readonly List<(ParamSpec Spec, Tensor Value)> _tensors = new();
    List<KeyValuePair<string, Module>>? _added;
    KeyValuePair<string, Module>[]? _children;
    List<(string Path, ForwardHook Hook)>? _hooks;
    Tensor[]? _parameters;
    int _parametersVersion = -1;
    int _ownVersion;

    /// <summary>Zeros on <see cref="Device.Current"/>, registered under the spec's name.</summary>
    protected Tensor Param(ParamSpec spec, params ReadOnlySpan<int> dims) => Register(spec, dims);
    /// <summary>Saved and moved with the module, never trained.</summary>
    protected Tensor Buffer(ParamSpec spec, params ReadOnlySpan<int> dims) => Register(spec, dims);

    Tensor Register(ParamSpec spec, ReadOnlySpan<int> dims)
    {
        ArgumentNullException.ThrowIfNull(spec);
        CheckKey(spec.Name);
        var value = Tensor.Persistent(Device.Current, dims);
        value.RequiresGrad = spec.Trainable;
        _tensors.Add((spec, value));
        _ownVersion++;
        return value;
    }

    /// <summary>A child known only at run time (list and dictionary entries).</summary>
    private protected void AddChild(string key, Module child)
    {
        ArgumentNullException.ThrowIfNull(child);
        CheckKey(key);
        (_added ??= new()).Add(new(key, child));
        _children = null;
        _ownVersion++;
    }

    void CheckKey(string key)
    {
        if (string.IsNullOrEmpty(key) || key.Contains('.') || key.Contains('/'))
            throw new ArgumentException($"'{key}' is not a part name: it must be non-empty, without '.' or '/'.");
        foreach (var (spec, _) in _tensors)
            if (spec.Name == key) throw new ArgumentException($"{GetType().Name} already has a part named '{key}'.");
        if (_added is not null)
            foreach (var (name, _) in _added)
                if (name == key) throw new ArgumentException($"{GetType().Name} already has a part named '{key}'.");
    }

    /// <summary>Trainable parameters in registration order; cached by <see cref="Version"/>.</summary>
    public IReadOnlyList<Tensor> Parameters()
    {
        int version = Version;
        if (_parameters is not null && _parametersVersion == version) return _parameters;
        var all = new List<Tensor>();
        foreach (var part in Parts())
            if (part.Spec.Trainable) all.Add(part.Value);
        _parameters = all.ToArray();
        _parametersVersion = version;
        return _parameters;
    }

    /// <summary>The number of trainable values.</summary>
    public int ParameterCount()
    {
        int count = 0;
        foreach (var p in Parameters()) count += p.Size;
        return count;
    }

    /// <summary>Parameters and buffers with dotted paths (<c>layers.0.weight</c>).</summary>
    public IEnumerable<KeyValuePair<string, Tensor>> NamedTensors()
    {
        foreach (var part in Parts()) yield return new(part.Path, part.Value);
    }

    public IEnumerable<KeyValuePair<string, ParamSpec>> NamedSpecs()
    {
        foreach (var part in Parts()) yield return new(part.Path, part.Spec);
    }

    /// <summary>The direct children: fields in declaration order (base classes first), then added entries.</summary>
    public IEnumerable<KeyValuePair<string, Module>> NamedChildren() => Children();

    /// <summary>The one init pass: each parameter's own <see cref="ParamSpec.Init"/>, else the scheme by role.</summary>
    public void Initialize(InitScheme scheme, Rng rng)
    {
        ArgumentNullException.ThrowIfNull(scheme);
        ArgumentNullException.ThrowIfNull(rng);
        foreach (var (_, spec, value) in Parts())
        {
            if (spec.Init is { } init) init(value, rng);
            else if (spec.Trainable) scheme.Fill(value, spec.Role, rng);
        }
    }

    /// <summary>Calls <paramref name="hook"/> after the forward pass of this module and of every descendant; dispose to remove.</summary>
    public IDisposable OnForward(ForwardHook hook)
    {
        ArgumentNullException.ThrowIfNull(hook);
        var hooked = new List<Module>();
        AddHook("", hook, hooked);
        return new HookRegistration(hook, hooked);
    }

    void AddHook(string path, ForwardHook hook, List<Module> hooked)
    {
        (_hooks ??= new()).Add((path, hook));
        hooked.Add(this);
        foreach (var (key, child) in Children()) child.AddHook(path.Length == 0 ? key : path + "." + key, hook, hooked);
    }

    sealed class HookRegistration(ForwardHook hook, List<Module> hooked) : IDisposable
    {
        public void Dispose()
        {
            foreach (var module in hooked) module._hooks?.RemoveAll(h => h.Hook == hook);
            hooked.Clear();
        }
    }

    private protected bool HasHooks => _hooks is { Count: > 0 };

    private protected void RunHooks(Tensor output)
    {
        if (_hooks is null) return;
        for (int i = 0; i < _hooks.Count; i++) _hooks[i].Hook(_hooks[i].Path, this, output);
    }

    /// <summary>Moves every parameter and buffer in place (the tensors stay the same objects). Create optimizers after.</summary>
    public Module To(Device device)
    {
        ArgumentNullException.ThrowIfNull(device);
        foreach (var part in Parts()) part.Value.MoveTo(device);
        return this;
    }

    /// <summary>Bumps when the tree's parts change; an optimizer stops with <c>nn.params_changed</c> if it moved.</summary>
    public int Version
    {
        get
        {
            int version = _ownVersion;
            foreach (var (_, child) in Children()) version += child.Version;
            return version;
        }
    }

    /// <summary>Copies every named tensor of <paramref name="source"/> (same structure): a hard target-network update.</summary>
    public void CopyFrom(Module source)
    {
        var (mine, theirs) = Matched(source);
        for (int i = 0; i < mine.Count; i++) mine[i].Value.CopyFrom(theirs[i].Value);
    }

    /// <summary><c>this = (1 - tau) · this + tau · source</c> over every named tensor: a Polyak target update.</summary>
    public void LerpFrom(Module source, float tau)
    {
        var (mine, theirs) = Matched(source);
        using var _ = Autograd.NoGrad();
        for (int i = 0; i < mine.Count; i++)
        {
            var target = mine[i].Value;
            target.CopyFrom(target * (1f - tau) + theirs[i].Value * tau);
        }
    }

    (List<Part> Mine, List<Part> Theirs) Matched(Module source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var mine = Parts();
        var theirs = source.Parts();
        if (mine.Count != theirs.Count)
            throw DiagnosticException.Of(StructureMismatch, GetType().Name,
                $"The source has {theirs.Count} tensors, this module {mine.Count}: both must have the same structure.");
        for (int i = 0; i < mine.Count; i++)
            if (mine[i].Path != theirs[i].Path || !mine[i].Value.Shape.SequenceEqual(theirs[i].Value.Shape))
                throw DiagnosticException.Of(StructureMismatch, mine[i].Path,
                    $"'{mine[i].Path}' {ShapeUtil.Format(mine[i].Value.Shape)} does not match the source's " +
                    $"'{theirs[i].Path}' {ShapeUtil.Format(theirs[i].Value.Shape)}.");
        return (mine, theirs);
    }

    public void Save(StateWriter w)
    {
        foreach (var part in Parts()) w.Tensor(part.Path, part.Value);
    }

    public void Load(StateReader r)
    {
        foreach (var part in Parts()) r.Tensor(part.Path, part.Value);
    }

    // ---- Parts ------------------------------------------------------------------------------------------------------

    readonly record struct Part(string Path, ParamSpec Spec, Tensor Value);

    List<Part> Parts()
    {
        var parts = new List<Part>();
        Collect("", parts);
        return parts;
    }

    void Collect(string prefix, List<Part> parts)
    {
        foreach (var (spec, value) in _tensors) parts.Add(new Part(prefix + spec.Name, spec, value));
        foreach (var (key, child) in Children()) child.Collect(prefix + key + ".", parts);
    }

    KeyValuePair<string, Module>[] Children()
    {
        if (_children is not null) return _children;
        var children = new List<KeyValuePair<string, Module>>();
        foreach (var field in ChildFields.Of(GetType()))
        {
            if (field.Info.GetValue(this) is not Module child) continue;
            if (!field.Info.IsInitOnly)
                RLLog.WarnOnce(MutableChild,
                    $"{GetType().Name}.{MemberName(field.Info)} holds a child module in a field that is not readonly; its parts are listed once. " +
                    "Make the field readonly (or a get-only property).", GetType().FullName ?? GetType().Name);
            children.Add(new(field.Key, child));
        }
        if (_added is not null)
        {
            foreach (var (key, _) in _added)
                foreach (var (fieldKey, _) in children)
                    if (fieldKey == key) throw new InvalidOperationException($"{GetType().Name}: a field and an entry both use the key '{key}'.");
            children.AddRange(_added);
        }
        _children = children.ToArray();
        return _children;
    }

    /// <summary>The instance fields of a module type that hold child modules, read once per type.</summary>
    static class ChildFields
    {
        static readonly ConcurrentDictionary<Type, (FieldInfo Info, string Key)[]> Cache = new();

        public static (FieldInfo Info, string Key)[] Of(Type type) => Cache.GetOrAdd(type, Scan);

        static (FieldInfo Info, string Key)[] Scan(Type type)
        {
            var chain = new List<Type>();
            for (var t = type; t is not null && t != typeof(Module); t = t.BaseType) chain.Add(t);
            chain.Reverse();
            var fields = new List<(FieldInfo, string)>();
            var keys = new HashSet<string>();
            foreach (var t in chain)
            {
                var declared = t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                Array.Sort(declared, (a, b) => a.MetadataToken.CompareTo(b.MetadataToken));
                foreach (var f in declared)
                {
                    if (!typeof(Module).IsAssignableFrom(f.FieldType)) continue;
                    string key = SnakeCase(MemberName(f));
                    if (!keys.Add(key)) throw new InvalidOperationException($"{type.Name}: two fields give the key '{key}'.");
                    fields.Add((f, key));
                }
            }
            return fields.ToArray();
        }
    }

    /// <summary>The field's name, or its property's for an auto-property, or its parameter's for a captured primary constructor parameter.</summary>
    internal static string MemberName(FieldInfo field)
    {
        string name = field.Name;
        if (name.StartsWith('<'))
        {
            int end = name.IndexOf('>');
            if (end > 1) return name[1..end];
        }
        return name;
    }

    /// <summary><c>_policyHead</c>, <c>policyHead</c>, <c>PolicyHead</c> → <c>policy_head</c>; <c>Q1Target</c> → <c>q1_target</c>; <c>MLPHead</c> → <c>mlp_head</c>.</summary>
    internal static string SnakeCase(string name)
    {
        name = name.TrimStart('_');
        var sb = new StringBuilder(name.Length + 4);
        for (int i = 0; i < name.Length; i++)
        {
            char c = name[i];
            if (char.IsUpper(c))
            {
                bool afterLowerOrDigit = i > 0 && (char.IsLower(name[i - 1]) || char.IsDigit(name[i - 1]));
                bool acronymEnd = i > 0 && char.IsUpper(name[i - 1]) && i + 1 < name.Length && char.IsLower(name[i + 1]);
                if ((afterLowerOrDigit || acronymEnd) && sb.Length > 0 && sb[^1] != '_') sb.Append('_');
                sb.Append(char.ToLowerInvariant(c));
            }
            else sb.Append(c);
        }
        return sb.ToString();
    }
}

/// <summary>A module with a forward pass: one non-virtual <see cref="Forward"/> around <see cref="Compute"/>.</summary>
public abstract class Module<TIn, TOut> : Module
{
    public TOut Forward(TIn input, in ForwardContext ctx = default)
    {
        var output = Compute(input, ctx);
        if (HasHooks && output is Tensor tensor) RunHooks(tensor);
        return output;
    }

    protected abstract TOut Compute(TIn input, in ForwardContext ctx);
}

/// <summary>One or more tensors in, one tensor out: base of layer modules and <see cref="SequentialModule"/>.</summary>
public abstract class TensorModule : Module<Layers.LayerInputs, Tensor>
{
    public Tensor Forward(Tensor input, in ForwardContext ctx = default) => Forward(new Layers.LayerInputs(input), ctx);
}

public static class ModuleExtensions
{
    /// <summary><see cref="Module.Initialize"/> that returns the module, for chaining (the instance method hides a same-named extension).</summary>
    public static TModule Initialized<TModule>(this TModule module, InitScheme scheme, Rng rng) where TModule : Module
    {
        module.Initialize(scheme, rng);
        return module;
    }
}
