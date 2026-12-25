using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Godot;
using GodotRL.Bridge;
using GodotRL.Observations;

namespace GodotRL;

/// <summary>
/// What a C# sensor declares its keys into, in <c>Declare(RLObservationDeclaration declaration)</c>: the keys its
/// <c>Write</c> writes, known without running the game.
/// <para>Each key crosses to the agent's GDScript declaration as the writer names it, so a declared key and a written one
/// compare by name. Used once, when a declaration is made.</para>
/// </summary>
/// <example>
/// <code>
/// protected override void Declare(RLObservationDeclaration declaration)
/// {
///     for (int i = 0; i &lt; Count; i++) declaration.Add(Distances[i]);
/// }
/// </code>
/// </example>
public sealed class RLObservationDeclaration
{
    static readonly MethodInfo AddValueKey = typeof(RLObservationDeclaration).GetMethod(nameof(Add))!;

    readonly GodotObject _target;
    readonly List<string> _names = [];

    internal RLObservationDeclaration(GodotObject target) => _target = target;

    /// <summary>Declares a value key; its numbers join the packed vector.</summary>
    public void Add<T>(ObservationKey<T> key) where T : unmanaged
    {
        ArgumentNullException.ThrowIfNull(key);
        _names.Clear();
        ObservationValueNames.Append(_names, key.Name, key.ObservedSize);
        _target.Call(RLContract.Sensor.Declaration.AddValues, _names.ToArray());
    }

    /// <summary>Declares a tensor key: a network input of its own with the key's shape.</summary>
    public void AddTensor(ObservationKey key)
    {
        ArgumentNullException.ThrowIfNull(key);
        _target.Call(RLContract.Sensor.Declaration.AddTensor, key.Name, key.DeclaredShape!.ToArray(), key.IsImage);
    }

    /// <summary>
    /// Declares every static key field of <paramref name="type"/> and its base classes, and each key of a static array or list of
    /// keys. A sensor does this by itself unless it overrides <c>Declare</c>.
    /// <para>Value keys and tensor keys; a base class's first, each class's in the order written.</para>
    /// </summary>
    public void AddStaticKeys(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);
        if (type.BaseType is { } baseType) AddStaticKeys(baseType);
        foreach (var field in type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                     .OrderBy(f => f.MetadataToken))
            AddField(field.GetValue(null));
    }

    void AddField(object? value)
    {
        if (value is System.Collections.IEnumerable keys && HoldsKeys(value.GetType()))
        {
            foreach (object? key in keys) AddField(key);
            return;
        }
        if (value is ObservationKey { DeclaredShape: not null } tensor)
        {
            AddTensor(tensor);
            return;
        }
        var type = value?.GetType();
        if (type is not { IsGenericType: true } || type.GetGenericTypeDefinition() != typeof(ObservationKey<>)) return;
        AddValueKey.MakeGenericMethod(type.GetGenericArguments()[0]).Invoke(this, [value]);
    }

    /// <summary>A collection typed as one of keys (<c>ObservationKey&lt;float&gt;[]</c>, a list of tensor keys); any other is not walked.</summary>
    static bool HoldsKeys(Type type) =>
        type.GetInterfaces().Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IEnumerable<>) && IsKey(i.GetGenericArguments()[0]));

    static bool IsKey(Type type) =>
        type == typeof(ObservationKey) || type.IsGenericType && type.GetGenericTypeDefinition() == typeof(ObservationKey<>);
}
