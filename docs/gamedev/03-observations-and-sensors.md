# 3. Observations and sensors

In this chapter you decide what an agent sees. You declare the values it reads, pick a range for each, add a built-in
ray sensor, and write a sensor of your own in GDScript and in C#.

An observation is what the agent sees when it decides. It is a list of numbers. The agent learns only from this list: a
fact that is not in it does not exist for the agent.

## What you'll build

A forager: the coin game of [Getting started](01-getting-started.md), with a wall between the player and the coins. The
agent sees through three things: values it writes itself (where it is, how much time is left, whether it hit a
wall on its last move), a ray sensor that tells it what is around it, and a sensor of its own that points to the nearest coin.

```text
Forager (Node2D)
├── Field (ColorRect)
├── Wall (StaticBody2D)         in the group "wall"
├── Coin1 (Area2D)              in the group "coin"
├── Coin2 (Area2D)              in the group "coin"
└── Player (CharacterBody2D)
    ├── Shape (CollisionShape2D)
    ├── Look (Sprite2D)
    └── Agent (RLAgent2D)
        ├── Rays (RLRayCastSensor2D)
        └── Nearest (NearestCoinSensor)
```

## Before you start

You need an agent with an action set and a behavior, as in [Agents](02-agents.md) and
[Getting started](01-getting-started.md). The coin and wall nodes are plain Godot nodes: put each coin in the group
`coin` and the wall in the group `wall` (**Node > Groups**).

## Steps

### 1. Know the rules

An agent writes its observations every time it decides. These rules hold for all of them:

- **Write the same number of values every time.** The number is fixed at the first decision. If a later decision writes
  more or fewer, the agent reports `agent.observation_changed`.
- **Write at least one value.** An agent that writes none reports `agent.no_observations`.
- **Every value has a name and a range.** The name shows in the editor and is saved in the model. The range is how
  GodotRL scales the value for training.
- **Declare every value before the game runs.** The plugin reads the declarations from your scripts to build the
  network before the first decision. If an agent writes a value it does not declare, or declares one it does not write,
  training stops at the start with `observation.undeclared`, naming the key.
- **A trained model fits only agents that write the same number of values.** If you change what an agent sees, train
  again. A model that does not fit is refused with `binding.observation_size`.

[Troubleshooting](12-troubleshooting.md#agent) explains every code this chapter names.

To choose what to write, ask what a player would look at to decide. Give the agent an arrow to the target instead of two
positions: it then does not have to work out the difference.

### 2. Declare the values you write

Declare each value once, as a key. A key has a name, a kind, and a range. Declare it as a `static var` on the agent, on
one line. The `static var` is the declaration: the plugin reads it without running the game, to show the values in the
Inspector (step 5) and to size the network ([Change the network](10-change-the-network.md)):

<!-- snippet: observations.keys -->
```gdscript
static var POSITION := RLObservationKey.vector2(&"position", 0.0, FIELD_SIZE)
static var TIME_LEFT := RLObservationKey.scalar(&"time_left", 0.0, 1.0)
static var HURT := RLObservationKey.flag(&"hurt")
```
<!-- /snippet -->

Keys that come in a set, such as one per leg, can be one `static var` Array:
`static var LEGS: Array[RLObservationKey] = [RLObservationKey.scalar(&"leg_0"), RLObservationKey.scalar(&"leg_1")]`.
Each key in it is declared.

Then write the values every time the agent decides:

<!-- snippet: observations.collect -->
```gdscript
func _collect_observations(obs: RLObservationWriter) -> void:
	obs.add(POSITION, player.position)
	obs.add(TIME_LEFT, 1.0 - float(get_episode_steps()) / EPISODE_STEPS)
	obs.add(HURT, hurt)
```
<!-- /snippet -->

`obs.add(key, value)` scales the value and appends it to the row. Write the keys in the same order every time. The
forager also needs its coins and its body:

<!-- snippet: observations.nodes -->
```gdscript
@export var coins: Array[Node2D]

@onready var player := get_parent() as CharacterBody2D
@onready var rng := RL.rng_for(self)
var hurt := false
```
<!-- /snippet -->

Set **Coins** in the Inspector to the two coin nodes.

### 3. Pick the kind of each value

The key's factory decides what kind of value it is and how many numbers it writes:

| Key | You pass | Numbers written |
|---|---|---|
| `RLObservationKey.scalar(name, low, high)` | a `float` or an `int` | 1 |
| `RLObservationKey.flag(name)` | a `bool` | 1: 0 or 1 |
| `RLObservationKey.vector2(name, low, high)` | a `Vector2` | 2 |
| `RLObservationKey.vector3(name, low, high)` | a `Vector3` | 3 |
| `RLObservationKey.values(name, size, low, high)` | a `PackedFloat32Array` of `size` numbers | `size` |
| `RLObservationKey.tensor(name, shape, low, high)` | a `PackedFloat32Array` of as many numbers as the shape holds | as many |

A tensor is an input of its own with a shape, such as a small grid of a map. Write it row by row, with the channels
last. It reaches the policy as a separate input named after its key. The other kinds share one list, the packed
vector. The policy gets its tensors in the order of their names, whatever order you write them in.

Here is one key of every kind, and a value written to each:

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

If you pass a value of the wrong type or size, the value is refused and the row is reported (`observation.bad_value`).

### 4. Pick a range for each value

The range says which values the game can make. GodotRL scales each value from its range to -1..1, which is the size
training works best with. A value at the low end is written as -1, the middle as 0 and the high end as 1. A value
outside the range is clamped to -1 or 1, so the policy never sees more.
If you leave the range out, it is -1 to 1, which suits a direction that is already a unit vector. The values above are
written like this:

| Value | Range | Written as |
|---|---|---|
| `SPEED` 5 | 0 to 10 | 0 |
| `TO_GOAL` (-50, 25) | -50 to 50 | -1 and 0.5 |
| `AMMO` 0, 15, 30 | 0 to 30 | -1, 0 and 1 |
| `ON_GROUND` true | none | 1 (a flag is written as it is: 0 or 1) |
| `SPEED` 20 | 0 to 10 | 1 (clamped) |

Pick a range that holds every value the game can make. If a range is too small, the agent cannot tell a big value from
a bigger one. A range that is far too large squeezes the values it sees to a short stretch near the middle. The first
range you try need not be exact: the scene check tells you when a value leaves its range.

A range needs a low end below its high end. An empty range is refused with `observation.bad_range`.

### 5. Check what the agent sees

There are three places to look:

- **The Inspector.** Select the behavior file, or the agent, and look at **What the agents send** at the bottom. It lists
  the keys with their sizes and ranges, the sensors below the agent, the actions, the reward sources and the metrics,
  all read from your scripts without running the game, the way training reads them. It does not list the keys inside a
  sensor.

  ![The What the agents send box: obs with the name and size of each value, the range of each, actions, rewards and metrics (shown for a sample agent)](images/03-behavior-sends.png)

- **The scene check.** **Train > Check scene** runs the scene for a moment and counts the observations. For the forager
  it reports `31 observations`: 8 ray distances, 16 ray classes (8 rays and 2 groups), 3 values from the sensor of
  your own, and 4 values from the agent. It also warns when a value leaves its range:

  ```text
  The observation 'position/0' went outside its range 0.0..100.0 in 56 of 60 steps (last 151.3643); the
  policy sees it clamped.
  ```

  A value that is not a number (`INF`, `NAN`) is an error (`observation.not_finite`).

- **The Agent dock.** While the game runs, the **Agent** tab (next to **Groups**) shows the values the selected agent
  sees, as the game gave them, with a bar for where each one lies in its range
  ([Watching training](08-watching-training.md#5-debug-one-agent-in-the-agent-dock)).

  ![The Observations part of the Agent dock: the name, value and a bar for each value (shown for a sample agent)](images/03-agent-dock-observations.png)

### 6. Add a ray sensor

A sensor is a node under an agent that writes observations for it. The agent finds every sensor below it and writes them
first, in the order they are in the tree, before its own values.

`RLRayCastSensor2D` and `RLRayCastSensor3D` are the sensors GodotRL ships. They cast a fan of rays from their position
and tell the agent how far away each ray hit something, and what kind of thing it was.

To make an agent see its surroundings, add an **RLRayCastSensor2D** (or **RLRayCastSensor3D**) as a child of the agent
and name it `Rays`. Set these in the Inspector:

| Setting | Default | What it does |
|---|---|---|
| **Ray Count** | 8 | How many rays, 1 to 128. |
| **Spread Degrees** | 120 | The angle the fan covers, 0 to 360. At 360 the rays spread evenly all around, with none doubled. |
| **Ray Length** | 300 in 2D, 10 in 3D | How far a ray sees, in the game's units. |
| **Collision Mask** | layer 1 | The physics layers the rays hit. |
| **Detect Groups** | empty | Node groups to tell apart. Each adds one value per ray. |
| **Collide With Areas** | off | Whether rays hit areas. |
| **Collide With Bodies** | on | Whether rays hit bodies. |
| **Debug Draw** | off | Draw the rays in the editor and in the running game: red up to a hit, green on a miss. |
| **Auto Collect** | on | Whether the agent writes the sensor on its own (step 7). |

The forager uses **Ray Count** 8, **Spread Degrees** 360, **Ray Length** 300 and **Detect Groups** `wall` and `coin`. Coins are
areas, so **Collide With Areas** is on.

The sensor writes two keys under its own name:

- `rays/distance`: one value per ray, the distance to what it hit as a share of **Ray Length**, scaled like any value. A
  ray that hit nothing writes 1. A hit halfway writes 0, and a hit right at the sensor writes -1.
- `rays/hit_class`: only with **Detect Groups**. For each ray, one value per group in the order of the list: 1 when the
  node the ray hit is in that group, else -1. The forager writes 16 of them, in the order ray 0 wall, ray 0 coin, ray 1
  wall, and so on.

Know these about the fan:

- **It turns with the sensor.** In 2D the middle ray points along the sensor's +X (its rotation). In 3D the rays fan out in
  the sensor's flat plane (x and z) around its forward direction, -Z. A player that does not rotate keeps its rays still,
  so give the sensor a rotating parent if the agent should look where it faces.
- **It sees past its own body.** Rays ignore the physics body the sensor sits under.
- **It follows the body.** An `RLAgent2D` or `RLAgent3D` has a position, so a sensor under it moves with the body.

### 7. Write a sensor of your own

A sensor of your own is a node that extends `RLSensor2D` (or `RLSensor3D`, or `RLSensor` for a game without positions)
and overrides `_write(obs)`. It does for one idea what the agent's `_collect_observations` does for the whole agent. This
one points to the nearest of its targets:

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

To add it, attach the script to a new node under the agent, name it `Nearest`, and set **Targets** to the coins. Its
node name becomes part of its keys' names: `nearest/direction/0`, `nearest/direction/1` and `nearest/distance`. The
name of a sensor node is turned into lowercase words joined by underscores, so `NearestCoin` gives `nearest_coin`.

Keep to these rules:

- Declare its keys as `static var` once, like the agent does. A sensor declares its `static var` keys by itself. Two
  sensors may use the same key name: the node name tells them apart.
- Write the same number of values every time. The sensor above writes 3 even when `targets` is empty.
- The node has the property `agent`, the agent it writes for. It is set before every `_write`.
- A sensor under another agent belongs to that agent, not to the outer one.

To write a sensor yourself, leave **Auto Collect** off and call `obs.add_sensor(sensor)` from `_collect_observations`.
A sensor that was already written for this row is skipped, so nothing is written twice.

#### Keys that follow the settings

A `static var` has one size. When the number of values follows a setting, such as how many coins a sensor reports,
build the key from the setting and declare it in `_declare(declaration)`:

<!-- snippet: observations.coin_distances_sensor -->
```gdscript
class_name CoinDistancesSensor
extends RLSensor2D

const MAX_DISTANCE := 600.0

@export var targets: Array[Node2D]
@export_range(1, 8) var slots := 2

var distances: RLObservationKey


func _declare(declaration: RLObservationDeclaration) -> void:
	declaration.add(_distances_key())


func _write(obs: RLObservationWriter) -> void:
	var found := PackedFloat32Array()
	for target in targets:
		found.append(global_position.distance_to(target.global_position))
	found.sort()
	var nearest := PackedFloat32Array()
	nearest.resize(slots)
	nearest.fill(MAX_DISTANCE)
	for i in mini(slots, found.size()):
		nearest[i] = found[i]
	obs.add(_distances_key(), nearest)


func _distances_key() -> RLObservationKey:
	if distances == null or distances.size != slots:
		distances = RLObservationKey.values(&"distances", slots, 0.0, MAX_DISTANCE)
	return distances
```
<!-- /snippet -->

`_declare` runs before the game runs, in the editor and at the start of training, with the settings the node has then.
It and `_write` use the same key, so the two always agree: with **Slots** at 3 the sensor declares and writes
`coins/distances/0` to `coins/distances/2`. The ray sensors do the same for their **Ray Count**.

A sensor that overrides `_declare` and leaves a key out stops training at the start:

```text
Agent 'Agent' writes 'coins/distances' (2 values), which it does not declare.
```

The agent itself has no `_declare`: its keys are its `static var`s. Put values whose number follows a setting in a sensor.

### 8. Write the same sensor in C#

A sensor works the same in C#. A GDScript agent finds it through the same node, so you can mix languages in one agent.
This needs the C# project of [Getting started](01-getting-started.md#before-you-start), and a **Build** after you change
the file. The C# class extends `RLSensor2D`, overrides `Write`, and declares its keys as `ObservationKey<T>`:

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

It writes the same values as the GDScript sensor, under the same key names. Its `static readonly` keys are its
declaration. For keys that follow the settings, override `Declare(RLObservationDeclaration declaration)`, the C# twin of
`_declare`. **Targets** shows in the Inspector as it does
for the GDScript sensor; set it to the two coins.

## What you see

- Select the forager's behavior: **What the agents send** lists `position`, `time_left` and `hurt`, and under it the
  sensors `Rays (RLRayCastSensor2D)` and `Nearest (NearestCoinSensor)`.
- **Check scene** on a training scene that copies the forager passes and counts 31 observations.
- Run the forager with **Debug Draw** on: eight rays circle the player. Those that hit the wall or a coin are red and
  short.
- After a training run, the model remembers what each value was called: `rays/distance/0` to `hurt`. A model plays only
  in an agent that writes the same number of values.

## Next

- [Actions](04-actions.md): what the agent can do, and how to forbid some of it.
- [Rewards and episodes](05-rewards-and-episodes.md): what pays, and when an attempt ends.
- [Training](06-training.md): the scene check, the Academy and the Train menu in depth.
