# Sensors

What an agent sees when it decides is its **observation**, a list of numbers. A **sensor** is a node under your agent
that adds to it. GodotRL has ray casts and a view of the other players ready to use, and you can write your own:

<!-- snippet: sensors.cheese_sensor -->
```gdscript
extends RLSensor2D

static var TO_CHEESE := RLObservationKey.vector2(&"to_cheese", -400.0, 400.0)
@export var cheese: Node2D


func _write(obs: RLObservationWriter) -> void:
	obs.add(TO_CHEESE, cheese.global_position - global_position)
```
<!-- /snippet -->

**On this page you will learn how to:**

- **Basic:** [add a ray sensor](#add-a-ray-sensor) · [tell things apart](#tell-things-apart) · [see the rays](#see-the-rays) · [turn the rays](#turn-the-rays-with-the-player) · [see the other players](#see-the-other-players) · [write your own sensor](#write-your-own-sensor) · [write it in C#](#write-it-in-c)
- **Advanced:** [read something from the agent](#read-something-from-the-agent) · [follow a setting](#let-a-setting-decide-the-number-of-values) · [add a sensor yourself](#add-a-sensor-yourself) · [look up and down in 3D](#look-up-and-down-in-3d)
- **Fix a problem:** [the rays miss things](#the-rays-miss-something) · [the rays start in the wrong place](#the-rays-start-in-the-wrong-place) · [`observation.undeclared`](#training-stops-with-observationundeclared) · [`agent.observation_changed`](#the-agent-reports-agentobservation_changed)
- **Look up:** [reference](#reference) · [the complete example](#the-complete-example)

---

# Basic

## Add a ray sensor

Add an `RLRayCastSensor2D` (or `RLRayCastSensor3D`) as a child of the agent:

```text
Mouse (CharacterBody2D)
└── Agent (RLAgent2D)
    └── Rays (RLRayCastSensor2D)
```

It casts a fan of rays and tells the agent how far away each one hit something. You write no code: the agent finds every
sensor below it by itself.

Set the fan in the Inspector: **Ray Count**, **Spread Degrees** (360 is all around) and **Ray Length**. The rays pass
through the body the sensor sits under.

Each ray gives one number: -1 for a hit right at the sensor, 0 for a hit halfway along the ray, and 1 for a hit at the far
end or no hit at all.

<details>
<summary><b>Read more:</b> what the agent gets from the rays</summary>

The ray sensor adds one number per ray, named after the node: `rays/distance/0`, `rays/distance/1` and so on.

The rays are cast when the agent decides, not on every frame.

With **Detect Groups**, the values are named `rays/hit_class/0` and on. They go ray by ray: ray 0's groups in the order of
the list, then ray 1's.

</details>

## Tell things apart

Put the things the agent should recognize in a group, here from the cheese's own script:

<!-- snippet: sensors.cheese_group -->
```gdscript
extends Area2D


func _ready() -> void:
	add_to_group(&"cheese")
```
<!-- /snippet -->

Then list the groups in **Detect Groups** on the ray sensor, for example `wall` and `cheese`. For each ray, the agent now
also gets one number per group: 1 when the ray hit something in that group, else -1.

You can also add a node to a group in the editor, under **Node > Groups**.

> [!WARNING]
> Put the group on the body or area that the ray hits, not on its parent.
>
> Rays skip areas until you turn **Collide With Areas** on.

## See the rays

Turn **Debug Draw** on. The editor shows the fan in green. In the running game a ray is red up to what it hit, and green
when it hit nothing.

## Turn the rays with the player

The fan is centred on the sensor's forward direction, so rotate the sensor to where the player heads. Call
this from `_on_actions()`, after the player has moved:

<!-- snippet: sensors.turn_rays -->
```gdscript
func turn_rays() -> void:
	if body.velocity != Vector2.ZERO:
		rays.rotation = body.velocity.angle()
```
<!-- /snippet -->

Forward is +X in 2D and -Z in 3D. A body that rotates turns the sensor with it, and then you need no code.

## See the other players

Add an `RLTeamSensor2D` (or `RLTeamSensor3D`) below the agent:

```text
Runner (CharacterBody2D)
└── Agent (RLAgent2D)
    └── Mates (RLTeamSensor2D)      Max Teammates: 3
```

It tells the agent where its teammates are and how fast they move, the nearest first. Raise **Max Opponents** to see the other
sides too. Both numbers are the most it can see. Empty places are filled with zeros, so a team may shrink or grow up to that
number.

Set **Sight Range** to the size of your arena, and **Top Speed** to how fast the players get.

<details>
<summary><b>Read more:</b> the values, and changing the team size later</summary>

For each place the agent gets whether somebody is there (`mates/teammate_in_match`), where (`mates/teammate_position`) and how
fast that body moves (`mates/teammate_velocity`). Opponents have the same with `opponent`.

Places and speeds are seen from the sensor and turn with it. A position is a share of **Sight Range**, and one further away
counts as at the edge. The speed is known for a `CharacterBody` and a `RigidBody`, and is 0 for other nodes.

Only agents that play are seen, not those that sit out or have ended.

The network has an input for every place. So train 2 against 2 with **Max Teammates** 4 when the same model must play 5 against
5 later.

</details>

## Write your own sensor

Extend `RLSensor2D`, `RLSensor3D` or `RLSensor` (no position) and override `_write()`:

<!-- snippet: sensors.cheese_sensor -->
```gdscript
extends RLSensor2D

static var TO_CHEESE := RLObservationKey.vector2(&"to_cheese", -400.0, 400.0)
@export var cheese: Node2D


func _write(obs: RLObservationWriter) -> void:
	obs.add(TO_CHEESE, cheese.global_position - global_position)
```
<!-- /snippet -->

Add a node with this script under the agent. The node's name goes in front of the value's name: a node called `Smell`
writes `smell/to_cheese`, and one called `NearestCoin` would write `nearest_coin/to_cheese`. So two sensors may use the
same key name.

The `static var` is a key: it names the value and gives its range. See [Observations](observations.md).

> [!WARNING]
> Write the same number of values every time, even when there is nothing to report.

## Write it in C#

Extend the C# `RLSensor2D` and override `Write`:

<!-- snippet: sensors.cheese_sensor_cs -->
```csharp
public partial class CheeseSensorCs : RLSensor2D
{
    static readonly ObservationKey<Vector2> ToCheese = new("to_cheese", -400f, 400f);

    [Export] public Node2D Cheese { get; set; } = null!;

    protected override void Write(RLObservationWriter obs) =>
        obs.Add(ToCheese, Cheese.GlobalPosition - GlobalPosition);
}
```
<!-- /snippet -->

Attach it to a node under the agent and build the project. A GDScript agent reads it like any other sensor. The file also
needs `using Godot;`, `using GodotRL;` and `using GodotRL.Observations;`.

---

# Advanced

## Read something from the agent

Inside `_write()`, `agent` is the agent the sensor is writing for:

<!-- snippet: sensors.body_velocity -->
```gdscript
extends RLSensor

static var VELOCITY := RLObservationKey.vector2(&"velocity", -200.0, 200.0)


func _write(obs: RLObservationWriter) -> void:
	var body := agent.get_parent() as CharacterBody2D
	obs.add(VELOCITY, body.velocity)
```
<!-- /snippet -->

This sensor has no settings, so you can put it under any agent whose parent is a `CharacterBody2D`.

<details>
<summary><b>Read more:</b> which agent a sensor belongs to, and in what order</summary>

A sensor belongs to the nearest agent above it. It may sit deeper than a direct child, under a plain grouping node for
instance.

Sensors are written in the order of the scene tree, before the agent's own `_collect_observations()`. So a row of
observations starts with the sensors' values and ends with the agent's.

</details>

## Let a setting decide the number of values

A `static var` key has one size. When the size follows a setting, make the key from the setting, in one function:

<!-- snippet: sensors.sized_key -->
```gdscript
const MAX_DISTANCE := 400.0

@export_range(1, 8) var slots := 3

var distances: RLObservationKey


func distances_key() -> RLObservationKey:
	if distances == null or distances.size != slots:
		distances = RLObservationKey.values(&"distances", slots, 0.0, MAX_DISTANCE)
	return distances
```
<!-- /snippet -->

Then override `_declare()` to declare it, and write with it:

<!-- snippet: sensors.declare -->
```gdscript
func _declare(declaration: RLObservationDeclaration) -> void:
	declaration.add(distances_key())


func _write(obs: RLObservationWriter) -> void:
	obs.add(distances_key(), nearest_distances())
```
<!-- /snippet -->

Both functions ask the same function for the key, so they always agree.

`_declare()` tells GodotRL what the sensor will write before the game runs. It also runs in the editor, so use only the
sensor's own settings in it. In C#, override `Declare`.

<details>
<summary><b>Read more:</b> why a sensor declares its values</summary>

The network has one input for each number the agent sees, so GodotRL must know the count before the first decision. The
editor uses the declaration to show the network. When training starts, it is compared with what the agent writes.

Without `_declare()`, a sensor declares the `static var` keys of its script.

</details>

## Add a sensor yourself

Turn **Auto Collect** off on a sensor, then add it where you want it in the agent:

<!-- snippet: sensors.add_by_hand -->
```gdscript
func _collect_observations(obs: RLObservationWriter) -> void:
	obs.add_sensor(crumbs)
```
<!-- /snippet -->

Its values then take that place among the agent's own, not among the other sensors'.

> [!WARNING]
> Add it at every decision, with no `if` around it, and keep the node below the agent. Never adding it, or adding one that
> is not below the agent, stops training with `observation.undeclared`. Adding it only sometimes reports
> `agent.observation_changed`.

## Look up and down in 3D

The 3D fan lies flat. Set the sensor's **Rotation** to 90 degrees around Z to make it stand upright:

```text
Agent (RLAgent3D)
├── Rays (RLRayCastSensor3D)        ← left, ahead, right
└── HeightRays (RLRayCastSensor3D)  ← up, ahead, down (Rotation z = 90)
```

With a **Spread Degrees** of 180, the upright fan reaches from straight up to straight down.

---

# Fix a problem

## The rays miss something

**Collide With Areas** is off by default, so an `Area2D` or `Area3D` is invisible to the rays. Turn it on.

If the rays miss a body too, check that its physics layer is in the sensor's **Collision Mask**.

## The rays start in the wrong place

A plain `Node` between the body and the sensor breaks the chain of positions.

```text
❌ Wrong                              ✅ Right

Mouse (CharacterBody2D)               Mouse (CharacterBody2D)
└── Senses (Node)                     └── Senses (Node2D)
    └── Rays (RLRayCastSensor2D)          └── Rays (RLRayCastSensor2D)
```

The same goes for an agent that is a plain `RLAgent`: use `RLAgent2D` or `RLAgent3D` above sensors that need a position.

## Training stops with `observation.undeclared`

The values the agent declares and the values it writes differ. The message names the value. Check for:

- a sensor with **Auto Collect** off that the agent does not add,
- a sensor passed to `obs.add_sensor()` that is not below the agent,
- a `_declare()` that leaves out a key that `_write()` writes.

## The agent reports `agent.observation_changed`

A sensor wrote more or fewer values than the first time. Fill the empty places with a fixed value, for example the
largest distance. Adding or removing a sensor while the game runs changes the number too.

---

# Reference

## Your own sensor

`RLSensor`, `RLSensor2D` and `RLSensor3D` have the same members.

<!-- api: RLSensor RLSensor2D RLSensor3D -->
**Settings in the Inspector**

- **Auto Collect** (`auto_collect`, default `true`): On: the agent above writes this sensor by itself, before its own `_collect_observations()`. Off: add it there yourself with `obs.add_sensor()`, at every decision; the sensor stays below the agent.

**Properties**

- `agent`: The agent this sensor is writing for. Set before every `_write()`; not yet set in `_declare()`.

**Functions you override**

- `_write(obs: RLObservationWriter)`: Write what the sensor sees, with `obs.add(key, value)`. Runs when the agent observes; write as many values every time.
- `_prepare()`: Override this to ask for something slow that several sensors can share. It runs on every sensor of every agent about to observe, before any of them runs `_write()`.
- `_needs_rendering() -> bool`: Override this to return true when the sensor reads drawn pixels. The game must then run in a window, not headless.
- `_declare(declaration: RLObservationDeclaration)`: Override this when the number of values follows a setting: call `declaration.add()` with each key `_write()` writes. Without it, the script's static `RLObservationKey` variables are declared. It also runs in the editor, without the game, so use only the sensor's own settings here.
<!-- /api -->

### In C#

<!-- api: RLSensor RLSensor2D RLSensor3D (C#) -->
**Settings in the Inspector**

- **Auto Collect** (`AutoCollect`, default `true`): On: the agent above writes this sensor by itself, before its own observations. Off: add it in the agent's `_collect_observations()` yourself with `obs.add_sensor()`, at every decision; the sensor stays below the agent.

**Properties**

- `Agent`: The agent this sensor is writing for. Set before every `Write`; not yet set in `Declare`.

**Functions you override**

- `Write(RLObservationWriter obs)` (required): Write what the sensor sees, with `obs.Add(key, value)`. Runs when the agent observes; write as many values every time.
- `Declare(RLObservationDeclaration declaration)`: Override this when the number of values follows a setting: call `declaration.Add()` with each key `Write` writes. Without it, the static `ObservationKey` fields of the class and its bases are declared. It also runs in the editor, without the game, so use only the sensor's own settings here.
- `Prepare()`: Override this to ask for something slow that several sensors can share. It runs on every sensor of every agent about to observe, before any of them runs `Write`.
<!-- /api -->

## RLRayCastSensor2D

It also has **Auto Collect**, from `RLSensor2D`.

<!-- api: RLRayCastSensor2D -->
**Settings in the Inspector**

- **Ray Count** (`ray_count`, default `8`): How many rays the fan has. Each adds one distance to the observation.
- **Spread Degrees** (`spread_degrees`, default `120.0`): The angle the fan covers, in degrees, around the sensor's forward direction. 360 spreads the rays evenly all around.
- **Ray Length** (`ray_length`, default `300.0`): How far each ray sees, in pixels. A distance is written as a share of this.
- **Collision Mask** (`collision_mask`, default `1`): The physics layers the rays hit.
- **Detect Groups** (`detect_groups`): Node groups to tell apart, such as wall and enemy. Each adds one `hit_class` value per ray: whether the body or area the ray hit is itself in that group.
- **Collide With Areas** (`collide_with_areas`, default `false`): Whether rays hit areas. Turn it on to see an Area2D such as a pickup.
- **Collide With Bodies** (`collide_with_bodies`, default `true`): Whether rays hit physics bodies, such as walls and characters.
- **Debug Draw** (`debug_draw`, default `false`): Draw the rays: in the editor, and while the game runs (red up to a hit, green on a miss).
<!-- /api -->

## RLRayCastSensor3D

It also has **Auto Collect**, from `RLSensor3D`.

<!-- api: RLRayCastSensor3D -->
**Settings in the Inspector**

- **Ray Count** (`ray_count`, default `8`): How many rays the fan has. Each adds one distance to the observation.
- **Spread Degrees** (`spread_degrees`, default `120.0`): The angle the fan covers, in degrees, around the sensor's forward direction. 360 spreads the rays evenly all around.
- **Ray Length** (`ray_length`, default `10.0`): How far each ray sees. A distance is written as a share of this.
- **Collision Mask** (`collision_mask`, default `1`): The physics layers the rays hit.
- **Detect Groups** (`detect_groups`): Node groups to tell apart, such as wall and enemy. Each adds one `hit_class` value per ray: whether the body or area the ray hit is itself in that group.
- **Collide With Areas** (`collide_with_areas`, default `false`): Whether rays hit areas. Turn it on to see an Area3D such as a pickup.
- **Collide With Bodies** (`collide_with_bodies`, default `true`): Whether rays hit physics bodies, such as walls and characters.
- **Debug Draw** (`debug_draw`, default `false`): Draw the rays: in the editor, and while the game runs (red up to a hit, green on a miss).
<!-- /api -->

## RLGridSensor2D

It also has **Auto Collect**, from `RLSensor2D`.

<!-- api: RLGridSensor2D -->
**Settings in the Inspector**

- **Cell Size** (`cell_size`, default `32.0`): How wide and high each cell is, in pixels. A tile of the same size as the cell fits one cell when they line up.
- **Grid Size** (`grid_size`, default `Vector2i(20, 20)`): How many cells the grid has: columns (across) and rows (from front to back).
- **Detect Groups** (`detect_groups`): Node groups to tell apart, such as wall and enemy. Each is one channel: whether a body or area that is itself in that group is in the cell. Empty: one channel for everything on the collision mask.
- **Collision Mask** (`collision_mask`, default `1`): The physics layers the grid sees.
- **Collide With Areas** (`collide_with_areas`, default `false`): Whether the grid sees areas. Turn it on to see an Area2D such as a pickup.
- **Collide With Bodies** (`collide_with_bodies`, default `true`): Whether the grid sees physics bodies, such as walls, characters and tiles.
- **Rotates With Agent** (`rotates_with_agent`, default `true`): On: the grid turns with the agent, so up in the picture is where the sensor faces. Off: the grid keeps the world's directions, so up in the picture is always the world's +X.
- **Debug Draw** (`debug_draw`, default `false`): Draw the grid: in the editor, and while the game runs (cells with something in them are filled, one color per group).
<!-- /api -->

## RLGridSensor3D

It also has **Auto Collect**, from `RLSensor3D`.

<!-- api: RLGridSensor3D -->
**Settings in the Inspector**

- **Cell Size** (`cell_size`, default `1.0`): How wide and deep each cell is, in meters.
- **Cell Height** (`cell_height`, default `1.0`): How high the cells are, half above and half below the sensor. Only what is between counts, so keep the floor out of it.
- **Grid Size** (`grid_size`, default `Vector2i(20, 20)`): How many cells the grid has: columns (across) and rows (from front to back).
- **Detect Groups** (`detect_groups`): Node groups to tell apart, such as wall and enemy. Each is one channel: whether a body or area that is itself in that group is in the cell. Empty: one channel for everything on the collision mask.
- **Collision Mask** (`collision_mask`, default `1`): The physics layers the grid sees.
- **Collide With Areas** (`collide_with_areas`, default `false`): Whether the grid sees areas. Turn it on to see an Area3D such as a pickup.
- **Collide With Bodies** (`collide_with_bodies`, default `true`): Whether the grid sees physics bodies, such as walls, characters and a GridMap. A SoftBody3D is never seen.
- **Rotates With Agent** (`rotates_with_agent`, default `true`): On: the grid turns and tilts with the agent, so up in the picture is where the sensor faces. Off: the grid keeps the world's directions, so up in the picture is always the world's -Z.
- **Debug Draw** (`debug_draw`, default `false`): Draw the grid: in the editor, and while the game runs (cells with something in them are filled, one color per group).
<!-- /api -->

## RLCameraSensor2D

It also has **Auto Collect**, from `RLSensor2D`.

<!-- api: RLCameraSensor2D -->
**Settings in the Inspector**

- **Image Size** (`image_size`, default `Vector2i(64, 64)`): The picture's width and height in pixels. Small pictures train much faster: 64 x 64 is enough for many games.
- **Color** (`color`, default `RGB`): What each pixel holds: RGB (three numbers) or grayscale (one number, a third of the data).
- **Stacked Frames** (`stacked_frames`, default `1`): How many pictures the agent sees at once: this one and the ones of its last decisions, the oldest first.
- **Zoom** (`zoom`, default `Vector2(0.1, 0.1)`): How close the camera is. At 1, one picture pixel is one game pixel; 0.1 shows an area ten times as wide and as high.
- **Rotates With Agent** (`rotates_with_agent`, default `true`): Turn the picture with the sensor, so the way it points (+X) is always to the right. Off: the picture stays upright.
- **Cull Mask** (`cull_mask`): The visibility layers the camera sees.
<!-- /api -->

## RLCameraSensor3D

It also has **Auto Collect**, from `RLSensor3D`.

<!-- api: RLCameraSensor3D -->
**Settings in the Inspector**

- **Image Size** (`image_size`, default `Vector2i(64, 64)`): The picture's width and height in pixels. Small pictures train much faster: 64 x 64 is enough for many games.
- **Color** (`color`, default `RGB`): What each pixel holds: RGB (three numbers) or grayscale (one number, a third of the data).
- **Stacked Frames** (`stacked_frames`, default `1`): How many pictures the agent sees at once: this one and the ones of its last decisions, the oldest first.
- **Fov** (`fov`, default `75.0`): The angle the camera sees from bottom to top, in degrees.
- **Near** (`near`, default `0.05`): Things nearer than this are not drawn, in meters.
- **Far** (`far`, default `4000.0`): Things farther than this are not drawn, in meters.
- **Cull Mask** (`cull_mask`): The render layers the camera sees.
<!-- /api -->

## RLTeamSensor2D

It also has **Auto Collect**, from `RLSensor2D`.

<!-- api: RLTeamSensor2D -->
**Settings in the Inspector**

- **Max Teammates** (`max_teammates`, default `3`): How many teammates the agent can see at once. Set it to the most you will ever play with: another number changes the network's input, so a trained model no longer fits.
- **Max Opponents** (`max_opponents`, default `0`): How many opponents the agent can see at once. Set it to the most you will ever play against, as with Max Teammates.
- **Sight Range** (`sight_range`, default `500.0`): The distance in pixels that counts as 1. One further away is still seen, at the edge.
- **Top Speed** (`top_speed`, default `300.0`): The speed in pixels per second that counts as 1.
<!-- /api -->

## RLTeamSensor3D

It also has **Auto Collect**, from `RLSensor3D`.

<!-- api: RLTeamSensor3D -->
**Settings in the Inspector**

- **Max Teammates** (`max_teammates`, default `3`): How many teammates the agent can see at once. Set it to the most you will ever play with: another number changes the network's input, so a trained model no longer fits.
- **Max Opponents** (`max_opponents`, default `0`): How many opponents the agent can see at once. Set it to the most you will ever play against, as with Max Teammates.
- **Sight Range** (`sight_range`, default `20.0`): The distance in meters that counts as 1. One further away is still seen, at the edge.
- **Top Speed** (`top_speed`, default `10.0`): The speed in meters per second that counts as 1.
<!-- /api -->

## The complete example

A mouse looks for cheese. The cheese sensor, the velocity sensor and the cheese script are shown whole above.

```text
Maze (Node2D)
├── Wall (StaticBody2D)           ← in the group "wall"
├── Cheese (Area2D)               ← puts itself in the group "cheese"
├── Crumb (Node2D)
└── Mouse (CharacterBody2D)
    └── Agent (RLAgent2D)
        ├── Rays (RLRayCastSensor2D)
        ├── Smell (CheeseSensor)
        ├── Crumbs (CrumbSensor)  ← Auto Collect off
        └── Motion (BodyVelocitySensor)
```

<details>
<summary>The agent, under the mouse's body</summary>

<!-- snippet: sensors.whole_agent -->
```gdscript
class_name MazeMouseAgent
extends RLAgent2D
## Under the mouse's body. It sees through its sensors only.

const SPEED := 120.0
const REACH := 20.0

class Actions:
	extends RLActionSet
	var move := Vector2.ZERO


var act := Actions.new()

@export var cheese: Node2D

@onready var body := get_parent() as CharacterBody2D
@onready var rays := $Rays as RLRayCastSensor2D
@onready var crumbs := $Crumbs as CrumbSensor
@onready var start := body.position


func _on_episode_begin() -> void:
	body.position = start


func _collect_observations(obs: RLObservationWriter) -> void:
	obs.add_sensor(crumbs)


func _on_actions() -> void:
	body.velocity = act.move * SPEED
	body.move_and_slide()
	turn_rays()
	if body.position.distance_to(cheese.position) < REACH:
		add_reward(1.0)
		end_episode(RL.EpisodeResult.SUCCESS)


func turn_rays() -> void:
	if body.velocity != Vector2.ZERO:
		rays.rotation = body.velocity.angle()


func _heuristic() -> void:
	act.move = Input.get_vector(&"ui_left", &"ui_right", &"ui_up", &"ui_down")
```
<!-- /snippet -->

</details>

<details>
<summary>The crumb sensor</summary>

<!-- snippet: sensors.whole_crumbs -->
```gdscript
class_name CrumbSensor
extends RLSensor2D
## The distances to the nearest crumbs. Slots says how many, so the number of values follows a setting.

@export var crumbs: Array[Node2D]

const MAX_DISTANCE := 400.0

@export_range(1, 8) var slots := 3

var distances: RLObservationKey


func distances_key() -> RLObservationKey:
	if distances == null or distances.size != slots:
		distances = RLObservationKey.values(&"distances", slots, 0.0, MAX_DISTANCE)
	return distances


func _declare(declaration: RLObservationDeclaration) -> void:
	declaration.add(distances_key())


func _write(obs: RLObservationWriter) -> void:
	obs.add(distances_key(), nearest_distances())


## Nearest first; a slot without a crumb reads as far away.
func nearest_distances() -> PackedFloat32Array:
	var found := PackedFloat32Array()
	for crumb in crumbs:
		found.append(global_position.distance_to(crumb.global_position))
	found.sort()
	while found.size() < slots:
		found.append(MAX_DISTANCE)
	return found.slice(0, slots)
```
<!-- /snippet -->

</details>

---

**Next:** [Observations](observations.md) · [Actions](actions.md) · [Editor and debugging](editor-and-debugging.md)
