# Observations

**Observations** are what the agent sees when it decides: a list of numbers that you write from your game.

<!-- snippet: observations.first -->
```gdscript
static var TO_COIN := RLObservationKey.vector2(&"to_coin", -500.0, 500.0)


func _collect_observations(obs: RLObservationWriter) -> void:
	obs.add(TO_COIN, coin.position - player.position)
```
<!-- /snippet -->

**On this page you will learn how to:**

- **Basic:** [declare what the agent sees](#declare-what-the-agent-sees) · [write the values](#write-the-values) · [pick a range](#pick-a-range) · [show the way to a target](#show-the-way-to-a-target) · [write other kinds of value](#write-other-kinds-of-value) · [give it a map](#give-it-a-map) · [give it a picture](#give-it-a-picture) · [declare a set of keys](#declare-a-set-of-keys) · [check what it sees](#check-what-it-sees)
- **Advanced:** [read a declaration](#read-a-declaration) · [follow a setting](#declare-keys-that-follow-a-setting) · [test what an agent writes](#test-what-an-agent-writes) · [write from C#](#write-from-c) · [add a value kind](#add-a-value-kind-of-your-own)
- **Fix a problem:** [`observation.undeclared`](#training-stops-with-observationundeclared) · [`agent.observation_changed`](#the-agent-reports-agentobservation_changed) · [outside its range](#check-scene-says-a-value-went-outside-its-range) · [`steps.image_range`](#the-run-fails-with-stepsimage_range) · [the model is refused](#the-model-no-longer-fits)
- **Look up:** [reference](#reference) · [the complete example](#the-complete-example)

---

# Basic

## Declare what the agent sees

Make one **key** for each thing the agent should know, as a `static var` on the agent script:

<!-- snippet: observations.keys -->
```gdscript
static var POSITION := RLObservationKey.vector2(&"position", 0.0, FIELD_SIZE)
static var TIME_LEFT := RLObservationKey.scalar(&"time_left", 0.0, 1.0)
static var HURT := RLObservationKey.flag(&"hurt")
```
<!-- /snippet -->

A key has a name, a kind (a number, a yes or no, a `Vector2`) and a range. The name shows in the editor and is saved in the
trained model, so give every key its own.

> [!WARNING]
> The `static var` is the **declaration**. GodotRL reads it before your game runs, to know what
> the agent will see. A key made anywhere else stops training.

## Write the values

Override `_collect_observations()` and add one value for each key:

<!-- snippet: observations.collect -->
```gdscript
func _collect_observations(obs: RLObservationWriter) -> void:
	obs.add(POSITION, player.position)
	obs.add(TIME_LEFT, 1.0 - float(get_episode_steps()) / EPISODE_STEPS)
	obs.add(HURT, hurt)
```
<!-- /snippet -->

The agent calls it every time it decides. `player` is the agent's body and `hurt` is an ordinary variable, set after each
move:

<!-- snippet: observations.hurt -->
```gdscript
player.move_and_slide()
hurt = player.get_slide_collision_count() > 0
```
<!-- /snippet -->

> [!WARNING]
> Write the same keys, in the same order, every time. The agent knows a number only by its place in the list. GodotRL
> stops the agent and reports `agent.observation_changed` when the count or the order changes.

<details>
<summary><b>Read more:</b> how to choose what the agent sees</summary>

Ask what a player would look at to decide. The agent learns only from this list: a fact that is not in it does not exist
for the agent. A moving platform needs its speed as well as its position. A time limit needs the time that is left.

Leave out what does not matter for the choice. Every extra number is something the agent has to learn to ignore.

To see things around the agent, such as walls, you usually do not write them yourself: add a [sensor](sensors.md).

</details>

## Pick a range

Give each key the lowest and highest value your game makes:

<!-- snippet: observations.ranges -->
```gdscript
static var SPEED := RLObservationKey.scalar(&"speed", 0.0, 300.0)
static var PAD_DISTANCE := RLObservationKey.scalar(&"pad_distance", 0.0, 500.0)
static var PAD_DIRECTION := RLObservationKey.vector2(&"pad_direction")
```
<!-- /snippet -->

GodotRL scales each value from its range to -1..1: the low end becomes -1, the middle 0 and the high end 1. A value outside
the range is **clamped**, so a speed of 500 looks the same as 300 here. Without a range, a key uses -1 to 1, which fits a
direction.

<details>
<summary><b>Read more:</b> what a good range is</summary>

An agent learns best from numbers of about the same size. A position of 800 next to a flag of 1 would drown the flag.

A range that is too small hides the difference between big values. A range that is far too big squeezes everything the
agent sees close together. The first guess does not need to be exact: [the scene check](#check-what-it-sees) tells you when
a value leaves its range. A range needs a low end below its high end, else the value is reported
(`observation.bad_range`) and written as 0.

</details>

## Show the way to a target

Write where the target is from the agent's point of view, not where both are:

<!-- snippet: observations.direction -->
```gdscript
var to_pad := pad.position - drone.position
obs.add(PAD_DIRECTION, to_pad.normalized())
obs.add(PAD_DISTANCE, to_pad.length())
```
<!-- /snippet -->

With two positions the agent first has to learn to subtract them. A direction and a distance say it outright, and they mean
the same everywhere in the level.

## Write other kinds of value

The function that makes the key decides what you pass to `add()`:

<!-- snippet: observations.kinds -->
```gdscript
static var SPEED := RLObservationKey.scalar(&"speed", 0.0, 10.0)
static var ON_GROUND := RLObservationKey.flag(&"on_ground")
static var TO_GOAL := RLObservationKey.vector2(&"to_goal", -50.0, 50.0)
static var AIM := RLObservationKey.vector3(&"aim", -1.0, 1.0)
static var AMMO := RLObservationKey.values(&"ammo", 3, 0.0, 30.0)
static var MAP := RLObservationKey.tensor(&"map", PackedInt32Array([2, 2]), 0.0, 3.0)
```
<!-- /snippet -->

<!-- snippet: observations.write_kinds -->
```gdscript
static func write(obs: RLObservationWriter) -> void:
	obs.add(SPEED, 5.0)
	obs.add(ON_GROUND, true)
	obs.add(TO_GOAL, Vector2(-50.0, 25.0))
	obs.add(AIM, Vector3.UP)
	obs.add(AMMO, PackedFloat32Array([0.0, 15.0, 30.0]))
	obs.add(MAP, PackedFloat32Array([0.0, 1.0, 2.0, 3.0]))
```
<!-- /snippet -->

`scalar` takes a `float` or an `int`, and `values` takes a packed array of the size you gave. A flag is not scaled: it is
written as 0 or 1. Everything else is scaled from its range, each number of a vector by the same one.

A value of the wrong type or size is refused and reported (`observation.bad_value`).

## Give it a map

Use a **tensor** key for a small grid, such as the walls around the agent:

<!-- snippet: observations.grid -->
```gdscript
static var MAP := RLObservationKey.tensor(&"map", PackedInt32Array([3, 3]), 0.0, 1.0)


func _collect_observations(obs: RLObservationWriter) -> void:
	obs.add(MAP, wall_cells())
```
<!-- /snippet -->

The values go row by row. `[3, 3]` is the shape: 3 rows of 3 cells. A tensor is an input of its own, so the agent can read
it as a picture, not as 9 unrelated numbers.

<details>
<summary><b>Read more:</b> shapes, names and order</summary>

For more than one number in each cell, add a last dimension for the channels: `[8, 8, 2]` is an 8 by 8 map with two numbers
per cell, and the two numbers of a cell sit next to each other in the array.

A tensor's name must be lowercase snake_case, with `/` between parts, such as `rays/hits`. All other values share one list,
the **vector**. Tensors are ordered by name, whatever order you write them in. How the network reads them is on
[Networks and layers](networks-and-layers.md).

</details>

## Give it a picture

Use an **image** key for a picture, with its height, its width and the numbers in each pixel:

<!-- snippet: observations.image -->
```gdscript
static var DRAWING := RLObservationKey.image(&"drawing", 28, 28, 1)


func _collect_observations(obs: RLObservationWriter) -> void:
	obs.add(DRAWING, brightness_of(drawing))


func brightness_of(image: Image) -> PackedFloat32Array:
	var copy := image.duplicate() as Image
	copy.convert(Image.FORMAT_RF)
	return copy.get_data().to_float32_array()
```
<!-- /snippet -->

Write the numbers from 0 to 1, row by row. An image is not scaled to -1..1: 0 stays 0. Use 3 numbers a pixel for color, and
`Image.FORMAT_RGBF` in place of `Image.FORMAT_RF`.

To show the game itself, you write none of this: add a [grid or a camera sensor](sensors.md#add-a-grid-sensor).

<details>
<summary><b>Read more:</b> image or tensor</summary>

Training keeps an image as bytes, a quarter of the memory of a tensor. One byte has 256 steps, so a value is rounded to the
nearest 1/255. The pixels of a picture and flags of 0 and 1 come back exactly as they were.

**Normalize Observations** leaves images alone. It does change a tensor.

So use an image for pictures and for grids of flags. Use a tensor when the numbers have another range, or need finer steps.

A picture needs a network that can [read images](networks-and-layers.md#read-images).

</details>

## Declare a set of keys

For one value per leg or per slot, put the keys in a `static var` array:

<!-- snippet: observations.key_set -->
```gdscript
static var FEET: Array[RLObservationKey] = [
	RLObservationKey.flag(&"left_foot"),
	RLObservationKey.flag(&"right_foot"),
]


func _collect_observations(obs: RLObservationWriter) -> void:
	for i in FEET.size():
		obs.add(FEET[i], feet_down[i])
```
<!-- /snippet -->

Each key in the array is declared, as if it had a `static var` of its own.

## Check what it sees

You have three places to look, and none needs extra code.

**Before the game runs**, select the agent or its behavior file and find **What the agents send** in the Inspector. It lists
the agent's keys with their sizes and ranges, and names the sensors below the agent, without the keys inside them:

![The What the agents send box: the name and size of each observation key, the range of each, then actions, rewards and metrics (shown for a sample agent)](images/observations-agents-send.png)

**Before you train**, run **Train > Check scene**. It plays the scene for a moment with random actions, counts the
observations and warns about values that leave their range.

**While the game runs**, the **Agent** dock shows what the selected agent sees, with a bar for where each value lies in its
range:

![The Observations part of the Agent dock: the name, value and a bar for each observation (shown for a sample agent)](images/observations-agent-dock.png)

More on both is on [Editor and debugging](editor-and-debugging.md).

---

# Advanced

## Read a declaration

`RLObservationDeclaration.of_agent()` tells you what an agent will write, without running it:

<!-- snippet: observations.declared -->
```gdscript
var declaration := RLObservationDeclaration.of_agent(agent)
print(declaration.names)    # what the agent will write
print(declaration.size())   # how many values that is
```
<!-- /snippet -->

It collects what every sensor below the agent declares, in tree order, then the static keys of the agent's script and the
scripts it extends. The editor builds the network view from it.

<details>
<summary><b>Read more:</b> what is compared when training starts</summary>

Training compares each agent's declaration with its first written row: the same key names, each with as many numbers, and
the same tensors with the same shapes. Order does not matter for this check, because only running the game shows the order of
the writes. Any difference stops the run with `observation.undeclared`, naming the key.

</details>

## Declare keys that follow a setting

A `static var` has one size. When the size follows a property, a [sensor](sensors.md) declares the key instead: see
[let a setting decide the number of values](sensors.md#let-a-setting-decide-the-number-of-values).

## Test what an agent writes

Hand the agent a writer of your own and look at what lands in it:

<!-- snippet: observations.peek -->
```gdscript
var writer := RLObservationWriter.new()
agent._collect_observations(writer)
print(writer.names)    # one name per value
print(writer.values)   # already scaled to -1..1
```
<!-- /snippet -->

This calls only the agent's `_collect_observations()`. For a sensor, set `writer.agent = agent` and then call `writer.add_sensor(sensor)`, so the
sensor can read its agent. A new writer records
`names` and `values`; turn `inspect` on to also keep the values as you gave them, in `raw_values`.

## Write from C#

A sensor can be written in C#, and a GDScript agent uses it like any other. Its keys are `static readonly ObservationKey<T>` fields:

<!-- snippet: observations.cs_keys -->
```csharp
static readonly ObservationKey<Vector2> Direction = new("direction");
static readonly ObservationKey<float> Distance = new("distance", 0f, MaxDistance);
```
<!-- /snippet -->

<!-- snippet: observations.cs_write -->
```csharp
protected override void Write(RLObservationWriter obs)
{
    var (offset, distance) = Nearest();
    obs.Add(Direction, offset.Normalized());
    obs.Add(Distance, distance);
}
```
<!-- /snippet -->

They are written under the sensor's node name, like a GDScript sensor's, and the fields are the declaration. For keys that follow a setting, override
`Declare(RLObservationDeclaration declaration)`. The file needs `using Godot;`, `using GodotRL;` and
`using GodotRL.Observations;`.

<details>
<summary>The whole C# sensor: the direction and distance of the nearest coin</summary>

<!-- snippet: observations.nearest_coin_sensor_cs -->
```csharp
public partial class NearestCoinSensorCs : RLSensor2D
{
    const float MaxDistance = 600f;

    static readonly ObservationKey<Vector2> Direction = new("direction");
    static readonly ObservationKey<float> Distance = new("distance", 0f, MaxDistance);

    [Export] public Godot.Collections.Array<Node2D> Targets { get; set; } = [];

    protected override void Write(RLObservationWriter obs)
    {
        var (offset, distance) = Nearest();
        obs.Add(Direction, offset.Normalized());
        obs.Add(Distance, distance);
    }

    (Vector2 Offset, float Distance) Nearest()
    {
        var offset = Vector2.Zero;
        float nearest = MaxDistance;
        foreach (var target in Targets)
        {
            var toTarget = target.GlobalPosition - GlobalPosition;
            if (toTarget.Length() < nearest)
            {
                nearest = toTarget.Length();
                offset = toTarget;
            }
        }
        return (offset, nearest);
    }
}
```
<!-- /snippet -->

</details>

<details>
<summary><b>Read more:</b> where C# keys differ</summary>

The type decides the kind: `ObservationKey<float>`, `<int>`, `<bool>`, `<Vector2>`, `<Vector3>`, or the type of a value kind
of your own. An `int` key with a whole range is a choice, written **one-hot** (one number per choice, 1 for the chosen one):
`new ObservationKey<int>("gear", 0, 3)` writes four numbers.

A tensor key is `ObservationKey.Tensor(name, dims)` and is written with `obs.AddTensor(key, values)`. It has no range: the
values are clamped to -1..1, so scale them yourself. An image key is `ObservationKey.Image(name, height, width, channels)`,
written the same way with values from 0 to 1. Key names are checked for every C# key: lowercase snake_case, with `/` between
parts.

</details>

## Add a value kind of your own

A **value kind** turns one C# type into numbers. Every key has one: a `Vector2` key uses the `vector2` kind. To add a value
kind, add these two files to your game's C# project: the type, and a class that derives from `ValueKind<T>`. Nothing is
registered. Compare with the built-in `Vector2Kind`.

The example is an angle. As plain numbers, 359 and 1 degrees are far apart; as cosine and sine they are close. First the
type, an unmanaged struct:

<!-- snippet: research_values.value -->
```csharp
public readonly record struct Angle(float Radians)
{
    public static Angle FromDegrees(float degrees) => new(degrees * MathF.PI / 180f);

    public float Degrees => Radians * 180f / MathF.PI;
}
```
<!-- /snippet -->

The kind derives from `ValueKind<Angle>` and gives an id with your own owner in front. `ValueKind<T>` is in
`GodotRL.Fields`:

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

- `SpaceOf` says the range of one value.
- `Encode` and `Decode` convert to the **flat form**, the numbers that are stored.
- `Observe` gives what the network sees, which may be another count: `ObservedSize` says how many. Without the two, a
  value with a range is scaled to -1..1.
- `Format` is the text shown for the value.

Check the kind with the **conformance kit**, the tests every kind must pass, on samples you choose. An empty list is a pass:

<!-- snippet: research_values.conformance -->
```csharp
var declaration = new FieldDeclaration("heading", typeof(Angle), null, null, null, "Patrol.Heading");
var failures = ValueKindConformance.Run(Catalog<ValueKind>.Of<AngleKind>(), declaration,
    [new Angle(0f), Angle.FromDegrees(90f), Angle.FromDegrees(-135f), new Angle(MathF.PI)]);
```
<!-- /snippet -->

Then a sensor writes values of your type like any other:

<!-- snippet: research_values.sensor_key -->
```csharp
static readonly ObservationKey<Angle> Heading = new("heading");
```
<!-- /snippet -->

<!-- snippet: research_values.sensor_write -->
```csharp
protected override void Write(RLObservationWriter obs)
{
    float toTarget = Target is null ? 0f : GetAngleTo(Target.GlobalPosition);
    obs.Add(Heading, new Angle(toTarget));
}
```
<!-- /snippet -->

> [!WARNING]
> GDScript knows only the built-in kinds. A GDScript script cannot declare a key of your kind; a C# sensor can, and the
> GDScript agent above it gets the numbers. C# needs the .NET build of Godot.

<details>
<summary><b>Read more:</b> what the kit checks, and where it can run</summary>

The kit checks that the kind binds and is found by its id, that each sample survives the trip to numbers and back, that
every observed number is finite (and within -1..1 for a bounded kind), and that converting allocates nothing.

It finds the kind through the catalog, which reads assemblies marked `[assembly: GodotRLExtension]`. The plugin's C# code
marks your game's assembly, so run the kit from a test inside your game project. A library of your own needs the attribute.

</details>

---

# Fix a problem

## Training stops with `observation.undeclared`

The agent writes a key that no `static var` declares. The message names the key.

❌ **Wrong**

<!-- snippet: observations.local_key_wrong -->
```gdscript
func _collect_observations(obs: RLObservationWriter) -> void:
	var to_coin := RLObservationKey.vector2(&"to_coin", -500.0, 500.0)
	obs.add(to_coin, coin.position - player.position)
```
<!-- /snippet -->

✅ **Right**

<!-- snippet: observations.first -->
```gdscript
static var TO_COIN := RLObservationKey.vector2(&"to_coin", -500.0, 500.0)


func _collect_observations(obs: RLObservationWriter) -> void:
	obs.add(TO_COIN, coin.position - player.position)
```
<!-- /snippet -->

The message also appears the other way round, when something is declared but not written. Check for a `static var` key you
no longer add, and for a sensor with **Auto Collect** off that you never write with `obs.add_sensor()`. A key added with
`add_value()` has no name and cannot be declared.

## The agent reports `agent.observation_changed`

A decision wrote more or fewer numbers than the first one, or the same keys in another order, usually because of an `if`.

❌ **Wrong**

<!-- snippet: observations.hidden_wrong -->
```gdscript
func _collect_observations(obs: RLObservationWriter) -> void:
	if coin.visible:
		obs.add(TO_COIN, coin.position - player.position)
```
<!-- /snippet -->

✅ **Right**

<!-- snippet: observations.hidden_right -->
```gdscript
static var COIN_IS_THERE := RLObservationKey.flag(&"coin_is_there")
static var TO_COIN := RLObservationKey.vector2(&"to_coin", -500.0, 500.0)


func _collect_observations(obs: RLObservationWriter) -> void:
	var to_coin := coin.position - player.position if coin.visible else Vector2.ZERO
	obs.add(COIN_IS_THERE, coin.visible)
	obs.add(TO_COIN, to_coin)
```
<!-- /snippet -->

Write a zero when there is nothing to report, and a flag that says so. An agent that writes nothing at all reports
`agent.no_observations`.

## Check scene says a value went outside its range

The network sees that value clamped. Widen the range where the key is declared, or limit the value before you add it. A
value that is infinite or not a number is an error (`observation.not_finite`): look for a division by zero.

## The run fails with `steps.image_range`

An image holds a value outside 0 to 1, usually a color from 0 to 255. Divide it by 255, or let `Image.convert()` do it as
[above](#give-it-a-picture). The agent's training ends at that step, and its model and a checkpoint from before it are saved. With several cores the
training window names the problem too. Other agents in the scene train on. For numbers on another scale, use `tensor()` with a range.

## The model no longer fits

A trained model expects the same number of observations as when it was trained. After you add or remove a key, train again.
A model that does not fit is refused with `binding.observation_size`.

---

# Reference

## RLObservationKey

<!-- api: RLObservationKey -->
**Properties**

- `name`: The key's name, shown in the editor and saved in the model.
- `size`: How many numbers one value of this key is.
- `shape`: A tensor key's shape (row by row, channels last); empty for any other key.
- `is_image`: Whether the key is an image: a tensor of numbers from 0 to 1 in 256 steps.
- `low`: The lowest value the game makes: written as -1.
- `high`: The highest value the game makes: written as 1.
- `kind`: What the key holds: `float`, `bool`, `vector2` or `vector3`.
- `scaled`: Whether values are scaled from the range. Off for a flag, which is written as 0 or 1.

**Functions you call**

- `scalar(name: StringName, low := -1.0, high := 1.0) -> RLObservationKey`: A key for one number (a float or an int).
- `flag(name: StringName) -> RLObservationKey`: A key for a yes or no, written as 1 or 0.
- `vector2(name: StringName, low := -1.0, high := 1.0) -> RLObservationKey`: A key for a Vector2: two numbers, each scaled from the same range.
- `vector3(name: StringName, low := -1.0, high := 1.0) -> RLObservationKey`: A key for a Vector3: three numbers, each scaled from the same range.
- `values(name: StringName, size: int, low := -1.0, high := 1.0) -> RLObservationKey`: A key for a fixed count of numbers, written from a packed array.
- `tensor(name: StringName, shape: PackedInt32Array, low := -1.0, high := 1.0) -> RLObservationKey`: A key for a grid or image: a network input of its own, with `shape_` numbers, row by row, channels last.
- `image(name: StringName, height: int, width: int, channels: int) -> RLObservationKey`: A key for an image: a grid of `height` rows, `width` columns and `channels` numbers per cell, each from 0 to 1 and written as it is.
- `is_tensor() -> bool`: True for a key made with `tensor()` or `image()`.
- `component_label(component: int) -> String`: What a person reads for the key's number at `component`: the name alone for one number, `to_goal.x` for a vector, `ammo/2` for several values.
<!-- /api -->

## RLObservationWriter

What `_collect_observations()` and a GDScript sensor's `_write()` receive:

<!-- api: RLObservationWriter -->
**Properties**

- `values`: The numbers written so far, scaled, in the order of the writes. Tensors are not in it.
- `names`: One name for each of `values`, such as `to_coin/0`. Filled until the first decision has fixed the layout.
- `labels`: One readable name for each of `values`, such as `to_coin.x`. Filled with `names`.
- `ranges`: For each of `values`, the range that was scaled to -1..1, from x to y; `NOT_SCALED` for one that is written as it is. Filled with `names`.
- `tensor_keys`: The keys of the tensors written, in the order of the writes.
- `tensor_names`: The full names of those tensors, with a sensor's name in front. Filled with `names`.
- `tensor_values`: The numbers of all tensors, scaled, in the order of the writes.
- `agent`: The agent being observed for.
- `inspect`: Turn it on to also keep every value as given, with its range, in the `raw_` arrays.
- `raw_values`: With `inspect` on: each of `values` before scaling.
- `raw_low`: With `inspect` on: the low end of the range for each of `raw_values`; -INF for a value added without a range.
- `raw_high`: With `inspect` on: the high end of the range for each of `raw_values`; INF for a value added without a range.
- `raw_tensor_values`: With `inspect` on: each of `tensor_values` before scaling; the range is its key's.

**Functions you call**

- `add_sensor(sensor: Node)`: Writes what a sensor sees, with the sensor's node name in front of its names. A sensor already written in this row is skipped.
- `add(key: RLObservationKey, value: Variant)`: Writes a value under a key, scaled to -1..1 from the key's range and clamped to it. Pass a float or int, a bool, a Vector2, a Vector3, or a packed array with the key's count of numbers.
- `add_value(value: float)`: Adds one number as it is, with no name, key or range. An agent cannot declare it, so training refuses it (observation.undeclared): use `add()`.
- `add_tensor(key: RLObservationKey, data: PackedFloat32Array)`: Writes a tensor key's numbers, row by row, channels last, each scaled like any value. `add()` does the same for a tensor key.
- `size() -> int`: How many numbers the row has so far, tensors included.
<!-- /api -->

What a C# sensor's `Write()` receives:

<!-- api: RLObservationWriter (C#) -->
**Functions you call**

- `Add<T>(ObservationKey<T> key, T value)`: Writes one value of the key's type, in the form the key's value kind gives it: a number with a range is scaled to -1..1.
- `AddTensor(ObservationKey key, ReadOnlySpan<float> values)`: Writes a tensor input of its own, row by row, channels last. The values are clamped to -1..1 (an image's to 0..1), not scaled, and there must be as many as the key's shape holds.
<!-- /api -->

## RLObservationDeclaration

What a GDScript sensor's `_declare()` receives, and what `of_agent()` returns:

<!-- api: RLObservationDeclaration -->
**Properties**

- `names`: One name for each number the agent will write into the packed vector, such as `rays/distance/3`.
- `tensor_names`: The full names of the tensors, in declaration order.
- `tensor_shapes`: The shape of each of `tensor_names`.
- `tensor_is_image`: Whether each of `tensor_names` is an image, 1 or 0.
- `undeclared_sensors`: The node paths of sensors that cannot declare what they write (they have no `_rl_sensor_declare`).
- `unread_scripts`: Scripts whose keys could not be read; in the editor, a script that does not compile.

**Functions you call**

- `of_agent(agent: Node) -> RLObservationDeclaration`: What an agent will write, read without running it: its sensors' declarations in tree order, then its static keys.
- `add(key: RLObservationKey)`: Declares a key: its numbers join the vector, or a tensor key becomes an input of its own.
- `add_tensor(key: RLObservationKey)`: Declares a tensor key. One whose name is not lowercase `snake_case` segments split by `/` is left out, as the writer refuses it.
- `add_static_keys(script: Script)`: Declares every static `RLObservationKey` variable of a script, and each key of a static Array of them, the base scripts first.
- `add_sensor(sensor: Node)`: Declares what a sensor writes, under its node name. A sensor without a declare method is listed in `undeclared_sensors`.
- `vector_size() -> int`: How many numbers the packed vector has, without tensors.
- `size() -> int`: How many numbers a row has, tensors included.
<!-- /api -->

What a C# sensor's `Declare()` receives:

<!-- api: RLObservationDeclaration (C#) -->
**Functions you call**

- `Add<T>(ObservationKey<T> key)`: Declares a value key; its numbers join the packed vector.
- `AddTensor(ObservationKey key)`: Declares a tensor key: a network input of its own with the key's shape.
- `AddStaticKeys(Type type)`: Declares every static key field of `type` and its base classes, and each key of a static array or list of keys. A sensor does this by itself unless it overrides `Declare`.
<!-- /api -->

## The complete example

A forager that collects coins. It sees its position, the time left and whether it bumped into something, plus what two
sensors below it report:

```text
Forager (Node2D)
├── Wall (StaticBody2D)         in the group "wall"
├── Coin1 (Area2D)              in the group "coin"
├── Coin2 (Area2D)              in the group "coin"
└── Player (CharacterBody2D)
    └── Agent (RLAgent2D)
        ├── Rays (RLRayCastSensor2D)
        └── Nearest (NearestCoinSensor)
```

<details>
<summary>The agent</summary>

<!-- snippet: observations.whole_forager -->
```gdscript
class_name ForagerAgent
extends RLAgent2D

enum Move { STAY, LEFT, RIGHT, UP, DOWN }

const DIRECTIONS: Dictionary[Move, Vector2] = {
	Move.STAY: Vector2.ZERO, Move.LEFT: Vector2.LEFT, Move.RIGHT: Vector2.RIGHT, Move.UP: Vector2.UP, Move.DOWN: Vector2.DOWN,
}

const FIELD_SIZE := 400.0
const SPEED := 150.0
const PICKUP_DISTANCE := 24.0
const EPISODE_STEPS := 200

static var POSITION := RLObservationKey.vector2(&"position", 0.0, FIELD_SIZE)
static var TIME_LEFT := RLObservationKey.scalar(&"time_left", 0.0, 1.0)
static var HURT := RLObservationKey.flag(&"hurt")
static var COIN := RLRewardSource.named(&"coin")
static var BUMP := RLRewardSource.named(&"bump")


class Actions:
	extends RLActionSet
	var move := RLChoice.from_enum(Move)


var act := Actions.new()

@export var coins: Array[Node2D]

@onready var player := get_parent() as CharacterBody2D
@onready var rng := RL.rng_for(self)
var hurt := false


func _on_episode_begin() -> void:
	player.position = Vector2(rng.randf_range(20.0, 150.0), rng.randf_range(20.0, FIELD_SIZE - 20.0))
	for coin in coins:
		_place(coin)
	hurt = false


func _collect_observations(obs: RLObservationWriter) -> void:
	obs.add(POSITION, player.position)
	obs.add(TIME_LEFT, 1.0 - float(get_episode_steps()) / EPISODE_STEPS)
	obs.add(HURT, hurt)


func _on_actions() -> void:
	player.velocity = DIRECTIONS[act.move.value] * SPEED
	player.move_and_slide()
	hurt = player.get_slide_collision_count() > 0
	if hurt:
		add_reward(-0.01, BUMP)
	for coin in coins:
		if player.position.distance_to(coin.position) < PICKUP_DISTANCE:
			add_reward(1.0, COIN)
			_place(coin)


func _heuristic() -> void:
	var input := Input.get_vector(&"ui_left", &"ui_right", &"ui_up", &"ui_down")
	if input == Vector2.ZERO:
		act.move.value = Move.STAY
	elif absf(input.x) > absf(input.y):
		act.move.value = Move.RIGHT if input.x > 0.0 else Move.LEFT
	else:
		act.move.value = Move.DOWN if input.y > 0.0 else Move.UP


func _place(coin: Node2D) -> void:
	coin.position = Vector2(rng.randf_range(250.0, FIELD_SIZE - 20.0), rng.randf_range(20.0, FIELD_SIZE - 20.0))
```
<!-- /snippet -->

</details>

<details>
<summary>The <code>Nearest</code> sensor, under the agent</summary>

<!-- snippet: observations.nearest_coin_sensor -->
```gdscript
class_name NearestCoinSensor
extends RLSensor2D

const MAX_DISTANCE := 600.0

static var DIRECTION := RLObservationKey.vector2(&"direction")
static var DISTANCE := RLObservationKey.scalar(&"distance", 0.0, MAX_DISTANCE)

@export var targets: Array[Node2D]


func _write(obs: RLObservationWriter) -> void:
	var offset := Vector2.ZERO
	var nearest := MAX_DISTANCE
	for target in targets:
		var to_target := target.global_position - global_position
		if to_target.length() < nearest:
			nearest = to_target.length()
			offset = to_target
	obs.add(DIRECTION, offset.normalized())
	obs.add(DISTANCE, nearest)
```
<!-- /snippet -->

</details>

---

**Next:** [Sensors](sensors.md) · [Actions](actions.md) · [Rewards](rewards.md)
