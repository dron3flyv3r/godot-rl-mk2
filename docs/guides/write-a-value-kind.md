# Write a value kind

Let an agent observe a type of your own: here an **angle**, which the network sees as cosine and sine.

<!-- snippet: research_values.sensor_write -->
```csharp
protected override void Write(RLObservationWriter obs)
{
    float toTarget = Target is null ? 0f : GetAngleTo(Target.GlobalPosition);
    obs.Add(Heading, new Angle(toTarget));
}
```
<!-- /snippet -->

**Steps:** [write the type](#write-the-value-type) · [write the kind](#write-the-kind) · [check it](#check-the-kind) · [use it in a struct](#use-it-in-a-struct) · [write a sensor](#write-the-sensor) · [put it on an agent](#put-it-on-an-agent)

## What you'll build

```text
Walker (RLAgent2D)            a GDScript agent
└── Compass (CompassSensor)   Target: the node to point at
```

A **value kind** turns one C# type into numbers. 359 and 1 degrees are far apart as plain numbers; their cosine and sine
are close. To add a kind you add files only, and the catalog finds them: `Angle.cs`, `AngleKind.cs` and, to write it,
`CompassSensor.cs`. You need the .NET build of Godot and C#. The built-in kinds to compare with are `FloatKind` and
`Vector2Kind`. [Observations](../systems/observations.md#add-a-value-kind-of-your-own) explains the seam.

## Write the value type

An unmanaged struct, a struct of plain numbers. The file needs `using System;`:

<!-- snippet: research_values.value -->
```csharp
public readonly record struct Angle(float Radians)
{
    public static Angle FromDegrees(float degrees) => new(degrees * MathF.PI / 180f);

    public float Degrees => Radians * 180f / MathF.PI;
}
```
<!-- /snippet -->

## Write the kind

Derive from `ValueKind<Angle>`. The file needs `using System;`, `using System.Globalization;`,
`using GodotRL.Diagnostics;` and `using GodotRL.Fields;`. Give it an id with your own owner in front, and a label:

<!-- snippet: research_values.kind_id -->
```csharp
public sealed class AngleKind : ValueKind<Angle>
{
    const float FullTurn = 2f * MathF.PI;

    public override string Id => "guide.angle";
    public override string Label => "Angle";
```
<!-- /snippet -->

Say the range of one stored value. An angle takes no `[Range]` or `[Choices]`, so refuse them:

<!-- snippet: research_values.kind_space -->
```csharp
protected override Space SpaceOf(FieldDeclaration declaration, DiagnosticList diagnostics)
{
    RefuseLimits(declaration, diagnostics);
    return Space.Box(-MathF.PI, MathF.PI, 1);
}
```
<!-- /snippet -->

Convert to the **flat form**, the numbers that are stored. Wrapping makes 450 degrees equal 90:

<!-- snippet: research_values.kind_flat -->
```csharp
public override void Encode(in Angle value, FieldSlot slot, Span<float> flat) =>
    flat[0] = MathF.IEEERemainder(value.Radians, FullTurn);

public override Angle Decode(ReadOnlySpan<float> flat, FieldSlot slot) => new(flat[0]);
```
<!-- /snippet -->

Say what the network sees. Here that is two numbers for one stored value:

<!-- snippet: research_values.kind_observed -->
```csharp
public override int ObservedSize(FieldSlot slot) => 2;

public override void Observe(in Angle value, FieldSlot slot, Span<float> into)
{
    into[0] = MathF.Cos(value.Radians);
    into[1] = MathF.Sin(value.Radians);
}
```
<!-- /snippet -->

Without these two, a value with a range is scaled to -1..1. Last, the text shown for a value:

<!-- snippet: research_values.kind_format -->
```csharp
public override string Format(in Angle value, FieldSlot slot) =>
    value.Degrees.ToString("0.#", CultureInfo.InvariantCulture) + "°";
```
<!-- /snippet -->

`FromData`, `ToData` and `Check` have defaults built from `Encode` and `Decode`. Override them to read other plain data,
such as a label, or to add rules.

## Check the kind

The catalog finds the class by its type or its id. The code that checks it needs `using System;`,
`using GodotRL.Diagnostics;`, `using GodotRL.Discovery;` and `using GodotRL.Fields;`:

<!-- snippet: research_values.catalog -->
```csharp
var kind = Catalog<ValueKind>.Of<AngleKind>();
var byId = Catalog<ValueKind>.Get("guide.angle");
```
<!-- /snippet -->

The **conformance kit** runs the tests every kind must pass. An empty list is a pass:

<!-- snippet: research_values.conformance -->
```csharp
var declaration = new FieldDeclaration("heading", typeof(Angle), null, null, null, "Patrol.Heading");
var failures = ValueKindConformance.Run(Catalog<ValueKind>.Of<AngleKind>(), declaration,
    [new Angle(0f), Angle.FromDegrees(90f), Angle.FromDegrees(-135f), new Angle(MathF.PI)]);
```
<!-- /snippet -->

Run it from a test inside your game project, whose assembly the catalog reads. See
[what the kit checks](../systems/observations.md#add-a-value-kind-of-your-own).

## Use it in a struct

A struct with a field of your type works without more code. Its file needs `using GodotRL.Fields;` for `[Range]`:

<!-- snippet: research_values.struct -->
```csharp
public struct Patrol
{
    public Angle Heading;
    [Range(0, 5)] public float Speed;
}
```
<!-- /snippet -->

`FieldSchema` turns it into a row of numbers and back:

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

The row is two numbers wide, angle and speed. Neither direction allocates when `schema.IsFast` is true, as it is here.
A [curriculum](../systems/curriculum.md) reads its parameters through the same schema.

## Write the sensor

A sensor is a node under an agent that writes observations. Derive from `RLSensor2D` (or `RLSensor3D`, or `RLSensor`). The
file needs `using Godot;`, `using GodotRL;` and `using GodotRL.Observations;`:

<!-- snippet: research_values.sensor_class -->
```csharp
[GlobalClass]
public partial class CompassSensor : RLSensor2D
{
    static readonly ObservationKey<Angle> Heading = new("heading");

    [Export] public Node2D? Target { get; set; }
```
<!-- /snippet -->

Write the value under the key:

<!-- snippet: research_values.sensor_write -->
```csharp
protected override void Write(RLObservationWriter obs)
{
    float toTarget = Target is null ? 0f : GetAngleTo(Target.GlobalPosition);
    obs.Add(Heading, new Angle(toTarget));
}
```
<!-- /snippet -->

Write the same number of values at every decision. See [Sensors](../systems/sensors.md#write-it-in-c).

## Put it on an agent

Build the project, add a **CompassSensor** under your agent with **Create New Node**, rename it to
`Compass`, and set **Target**. The agent can
be a GDScript one: it needs no change. With **Auto Collect** on (the default), the sensor is written by itself.

## What you see

- The observation has two more values, `compass/heading/0` and `compass/heading/1`: cosine and sine, under the node's
  name. Sensors come before what the agent writes itself.
- With the target straight below, they read 0 and 1.

> [!WARNING]
> GDScript knows only the built-in kinds, so a GDScript script cannot declare a key of yours. A game that plays its
> model on the web or without .NET must write the same numbers from a GDScript sensor.

<details>
<summary>The whole kind and sensor</summary>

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

</details>

---

**Next:** [Observations](../systems/observations.md) · [Write a layer](write-a-layer.md) · [Test an extension](test-an-extension.md)
