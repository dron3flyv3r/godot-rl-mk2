# 4. Observations and values

In this chapter you add a new kind of value that an agent can observe, and a sensor that writes it. You also see how the
plugin stores a value as numbers, how a network sees it, and where the GDScript side stops.

An observation is what the agent sees when it decides. The network takes numbers only, so every value an agent observes
becomes a few numbers. A value kind says how: how many numbers, in what range, and how to turn the value into them and
back.

## What you'll build

An **angle**. Two numbers close in meaning, 359 degrees and 1 degree, are far apart as plain numbers. Your kind stores an
angle as one number in the range -pi to pi, and shows it to the network as its cosine and its sine, which are always
between -1 and 1 and are close for close angles.

- `Angle`: the value type, a small struct.
- `AngleKind` (`guide.angle`): the value kind.
- `Patrol`: a struct with an `Angle` field, to see the field schema read it.
- `CompassSensor`: a sensor node that writes the angle from itself to a target.

To add a value kind, add these files. Nothing else changes: the catalog finds the kind, and a struct with a field of its
type is read through it.

| File | What it is | Reference |
|---|---|---|
| `Angle.cs` | The value type: an unmanaged struct. | `Vector2` (a Godot type) |
| `AngleKind.cs` | The kind: derives from `ValueKind<Angle>`. | `FloatKind`, `Vector2Kind` |
| `CompassSensor.cs` | A sensor that writes values of the kind. | `RLRayCastSensor2D` (GDScript) |

The code is in `tests/godot/guide/research/values/` in the GodotRL repository.

## Before you start

- Read [Getting started](../gamedev/01-getting-started.md): its agent observes the vector to the coin.
- Your project builds the C# core as a library of its own, so the catalog finds kinds in your game assembly.
- Give the kind an owner in its id: `guide.angle`. The built-in kinds (`float`, `int`, `bool`, `enum`, `vector2`,
  `vector3`) have none.

## Steps

### 1. See how a game declares an observation

A GDScript agent declares a typed key and writes a value under it. This is the everyday level:

<!-- snippet: getting_started.observation_key -->
```gdscript
static var TO_COIN := RLObservationKey.vector2(&"to_coin", -FIELD_SIZE, FIELD_SIZE)
```
<!-- /snippet -->

<!-- snippet: getting_started.observations -->
```gdscript
func _collect_observations(obs: RLObservationWriter) -> void:
	obs.add(TO_COIN, coin.position - player.position)
```
<!-- /snippet -->

`RLObservationKey.vector2` is a key of the `vector2` kind with a range. The network sees the value scaled from that range
to -1 to 1, and the observation gets two inputs, one for each axis. In C# the same key is
`ObservationKey<Vector2>`, and the kind behind it is `Vector2Kind`. A kind is the primitive under every key.

### 2. Write the value type

A kind encodes one C# type. The type is `unmanaged`: a struct of plain numbers.

<!-- snippet: research_values.value -->
```csharp
public readonly record struct Angle(float Radians)
{
    public static Angle FromDegrees(float degrees) => new(degrees * MathF.PI / 180f);

    public float Degrees => Radians * 180f / MathF.PI;
}
```
<!-- /snippet -->

### 3. Write the kind

<!-- snippet: research_values.kind -->
```csharp
public sealed class AngleKind : ValueKind<Angle>
{
    const float FullTurn = 2f * MathF.PI;

    public override string Id => "guide.angle";
    public override string Label => "Angle";

    protected override Space SpaceOf(FieldDeclaration declaration, DiagnosticList diagnostics)
    {
        RefuseLimits(declaration, diagnostics);
        return Space.Box(-MathF.PI, MathF.PI, 1);
    }

    public override void Encode(in Angle value, FieldSlot slot, Span<float> flat) =>
        flat[0] = MathF.IEEERemainder(value.Radians, FullTurn);

    public override Angle Decode(ReadOnlySpan<float> flat, FieldSlot slot) => new(flat[0]);

    public override int ObservedSize(FieldSlot slot) => 2;

    public override void Observe(in Angle value, FieldSlot slot, Span<float> into)
    {
        into[0] = MathF.Cos(value.Radians);
        into[1] = MathF.Sin(value.Radians);
    }

    public override string Format(in Angle value, FieldSlot slot) =>
        value.Degrees.ToString("0.#", CultureInfo.InvariantCulture) + "°";
}
```
<!-- /snippet -->

The members, in the order of the snippet:

- `Id` and `Label` name the kind in files and the editor.
- `SpaceOf` declares what one field of the kind looks like: a `Box` of numbers with a low, a high and a size, or a discrete
  set of choices. It also checks the declaration. `RefuseLimits` reports a `[Range]` or `[Choices]` on a field that does
  not take one. This kind takes none: its range is always -pi to pi.
- `Encode` and `Decode` convert between the value and its **flat form**, the numbers stored in a row of data (a curriculum's
  parameters, an action, a saved setting). Here one number, wrapped to -pi to pi, so that 450 degrees is stored as 90.
- `ObservedSize` and `Observe` give the **observation form**, what the network gets. The default is the flat form scaled
  from the range to -1 to 1. An angle overrides it: two numbers, cosine and sine. A key of this kind adds two inputs.
- `Format` is the text for the editor and for messages.

`FromData`, `ToData` and `Check` have defaults built from `Encode` and `Decode`. Override them for a kind that reads other
plain data (a label for a choice) or has rules of its own.

### 4. Check the kind

The catalog finds the kind. The conformance kit then runs the checks every kind must pass, on samples you choose:

<!-- snippet: research_values.catalog -->
```csharp
var kind = Catalog<ValueKind>.Of<AngleKind>();
var byId = Catalog<ValueKind>.Get("guide.angle");
```
<!-- /snippet -->

<!-- snippet: research_values.conformance -->
```csharp
var declaration = new FieldDeclaration("heading", typeof(Angle), null, null, null, "Patrol.Heading");
var failures = ValueKindConformance.Run(Catalog<ValueKind>.Of<AngleKind>(), declaration,
    [new Angle(0f), Angle.FromDegrees(90f), Angle.FromDegrees(-135f), new Angle(MathF.PI)]);
```
<!-- /snippet -->

The kit checks that the kind binds without problems and is reachable by its id, that the flat form and the plain-data form
of each sample round-trip, that every observed number is finite and, for a bounded kind, between -1 and 1, that `Observe`
writes no more than `ObservedSize` numbers, that `Check` accepts the sample, and that encoding, decoding and observing
allocate nothing. It returns the list of what failed, so an empty list is a pass. [Testing extensions](10-testing-extensions.md)
lists the kit of every family.

The kit finds the kind through the catalog, and the catalog reads only assemblies marked as GodotRL extensions: the plugin
core and your game project. A test project of your own is not marked, so run the kit from a test inside your game project
(here, a Godot test that calls a small C# fixture).

### 5. Use the kind in a struct

A struct of fields is read once into a `FieldSchema`. Each public field becomes a slot through the kind of its type, and
`[Range]` sets the limits:

<!-- snippet: research_values.struct -->
```csharp
public struct Patrol
{
    public Angle Heading;
    [Range(0, 5)] public float Speed;
}
```
<!-- /snippet -->

<!-- snippet: research_values.schema -->
```csharp
var schema = FieldSchema.For<Patrol>();
var flat = new float[schema.Size];
var patrol = new Patrol { Heading = Angle.FromDegrees(90f), Speed = 2.5f };
schema.Read(in patrol, flat);
var back = default(Patrol);
schema.Write(ref back, flat);
```
<!-- /snippet -->

The schema is two numbers wide: one for the angle, one for the speed. `Read` writes a value into a row and `Write` reads
it back. Both allocate nothing, because the schema reads the fields at their byte offsets (`IsFast`). The curriculum reads its
parameters through the same kind of schema ([Curriculum and modules](06-curriculum-and-modules.md#1-declare-the-parameters-in-the-game)).

### 6. Write a sensor

A sensor is a node under an agent that writes observations for it ([Observations and
sensors](../gamedev/03-observations-and-sensors.md#6-add-a-ray-sensor) shows them from the game's side). In C#, derive from `RLSensor2D` (or `RLSensor3D`, or
`RLSensor` for a node with no position) and override `Write`:

<!-- snippet: research_values.sensor -->
```csharp
[GlobalClass]
public partial class CompassSensor : RLSensor2D
{
    static readonly ObservationKey<Angle> Heading = new("heading");

    [Export] public Node2D? Target { get; set; }

    protected override void Write(RLObservationWriter obs)
    {
        float toTarget = Target is null ? 0f : GetAngleTo(Target.GlobalPosition);
        obs.Add(Heading, new Angle(toTarget));
    }
}
```
<!-- /snippet -->

- A key is a `static readonly ObservationKey<T>`: make it once. `obs.Add(key, value)` writes the value in the key's
  observation form, so an `Angle` adds two numbers.
- Every decision must write the same number of values, because the network's input has a fixed size.
- The agent writes its sensors before its own observations. The names of the sensor's keys get the sensor's node name in
  front, so a node named `Compass` gives `compass/heading/0` and `compass/heading/1`.
- `[GlobalClass]` makes the node appear in the **Create New Node** dialog. `[Export]` properties show in the Inspector, like
  **Target** here. Every sensor also has **Auto Collect**: when it is on, the agent writes the sensor by itself. Turn it
  off to write the sensor from the agent's own code.
- A GDScript agent uses a C# sensor with no change. The agent finds the sensor through the sensor protocol, the one a
  GDScript sensor also follows.

In the example's test, a GDScript agent carries a `Compass` sensor whose target is straight below it. The observation names
are `compass/heading/0` and `compass/heading/1`, and the values are 0 and 1: the cosine and the sine of a quarter turn.

### 7. Know where GDScript stops

GDScript has its own twin of every built-in kind, as the classes of `runtime/io/value_kinds.gd`. Each one extends `Kind`
and handles one kind id. A test requires one for every built-in id, and `find(id)` returns nothing for an id outside
that file. Today an outside kind has no GDScript twin, and a GDScript script cannot declare a key or a field of an
outside kind. A C# sensor can write one, as `CompassSensor` does, and a GDScript agent then sees only numbers. A C# sensor runs only
in the .NET build of Godot. A game that plays its model on the web or in a standard build writes the same numbers from
a GDScript sensor.

## What you see

- The kind is in `Catalog<ValueKind>` next to the built-in ones, with no registration.
- An agent with a **Compass** child node gets two more observation inputs, named `compass/heading/0` and
  `compass/heading/1`.

## Next

- [The training loop](05-training-loop.md): drive training from code.
- [Networks and layers](03-networks-and-layers.md): the network that takes these numbers.
- [Testing extensions](10-testing-extensions.md): the value kind kit and the other kits.
