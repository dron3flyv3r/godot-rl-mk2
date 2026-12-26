# Sensors

What an agent sees when it decides is its **observation**, a list of numbers. A **sensor** is a node under your agent
that adds to it. GodotRL has ray casts, a grid, a camera and a view of the other players ready to use, and you can write your
own:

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

- **Basic:** [add a ray sensor](#add-a-ray-sensor) · [tell things apart](#tell-things-apart) · [see the rays](#see-the-rays) · [turn the rays](#turn-the-rays-with-the-player) · [add a grid sensor](#add-a-grid-sensor) · [add a camera](#add-a-camera) · [see the other players](#see-the-other-players) · [write your own sensor](#write-your-own-sensor) · [write it in C#](#write-it-in-c)
- **Advanced:** [read something from the agent](#read-something-from-the-agent) · [follow a setting](#let-a-setting-decide-the-number-of-values) · [add a sensor yourself](#add-a-sensor-yourself) · [look up and down in 3D](#look-up-and-down-in-3d) · [tile maps in a grid](#show-a-tile-map-in-the-grid) · [what a grid costs](#know-what-a-grid-costs) · [show movement](#show-how-things-move) · [hide the agent's body](#hide-the-agents-own-body-from-its-camera) · [look at what the camera sees](#look-at-what-the-camera-sees) · [train with a camera](#train-with-a-camera) · [ship an agent that sees pictures](#ship-an-agent-that-sees-pictures) · [share slow work](#share-slow-work-between-sensors) · [read drawn pixels](#read-drawn-pixels-yourself)
- **Fix a problem:** [the rays miss things](#the-rays-miss-something) · [the rays start in the wrong place](#the-rays-start-in-the-wrong-place) · [`observation.undeclared`](#training-stops-with-observationundeclared) · [`agent.observation_changed`](#the-agent-reports-agentobservation_changed) · [the grid misses things](#the-grid-misses-something) · [the grid looks turned](#the-grid-looks-turned) · [black pictures](#the-camera-pictures-are-black) · [Train headless is greyed out](#train-headless-is-greyed-out) · [another arena in the picture](#the-camera-sees-another-arena) · [a change shows one picture late](#a-change-shows-one-picture-late)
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

## Add a grid sensor

Rays see thin lines. To show the agent everything around it, add an `RLGridSensor2D` (or `RLGridSensor3D`):

```text
Mouse (CharacterBody2D)
└── Agent (RLAgent2D)
    └── Cells (RLGridSensor2D)
            Cell Size            32
            Grid Size            9, 9
            Detect Groups        wall, cheese
            Collide With Areas   On
```

It lays a grid of cells over the game, with the sensor in the middle, and tells the agent which cells hold something. Each group
in **Detect Groups** gets a grid of its own. Here the wall is three cells ahead and the cheese two cells to the left:

```text
.  .  .  .  .  .  .  .  .
.  #  #  #  #  #  #  #  .       #  the wall
.  .  .  .  .  .  .  .  .
.  .  .  .  .  .  .  .  .
.  .  c  .  M  .  .  .  .       c  the cheese, M  the mouse
.  .  .  .  .  .  .  .  .
.  .  .  .  .  .  .  .  .
.  .  .  .  .  .  .  .  .
.  .  .  .  .  .  .  .  .
```

Up in the grid is where the sensor faces: +X in 2D, -Z in 3D. The mouse itself is not in it. Put the things to see
[in groups](#tell-things-apart), on the body or area itself. Turn **Debug Draw** on to see the grid in the editor and in the
running game.

Then give the behavior a network that can read pictures: click its **Network** field and pick **New RLConvNetwork**. See
[choose a network for a grid or a camera](networks-and-layers.md#choose-a-network-for-a-grid-or-a-camera).

> [!NOTE]
> The 3D grid is flat and seen from above. **Cell Height** is how high it reaches, half above and half below the sensor.
> Keep the floor out of it: a floor that is in a group fills every cell.

<details>
<summary><b>Read more:</b> how big to make the grid</summary>

Start with cells about as big as the smallest thing that matters, and as few of them as the agent needs to see ahead. Twice
as many cells across and down is four times as many numbers.

With no groups, the grid has one layer that shows everything on the **Collision Mask**. A thing in two groups shows in both.

Turn **Rotates With Agent** off when directions in the world matter more than what is ahead. Up in the grid is then
always the world's +X in 2D and -Z in 3D.

</details>

## Add a camera

To let the agent see the game as it is drawn, add an `RLCameraSensor2D` (or `RLCameraSensor3D`):

```text
Mouse (CharacterBody2D)
└── Agent (RLAgent2D)
    └── Eye (RLCameraSensor2D)
            Image Size   64, 64
            Color        Rgb
            Zoom         0.2, 0.2
```

The agent gets a small picture each time it decides. It never shows in the game's window, and the user interface is not in it.

In 2D the sensor is in the middle of the picture, and the picture turns with it; turn **Rotates With Agent** off to keep it
upright. A body flipped with a negative **Scale** mirrors the picture, as it mirrors a grid. **Zoom** says how much it shows: 64
pixels at 0.2 are 320 pixels of your game. In 3D the camera looks along -Z, like a `Camera3D`, and has a **Fov**.

Pick **New RLConvNetwork** as the behavior's **Network**, as for a grid.

> [!WARNING]
> A camera needs a window. Start with **Train**, not **Train headless**. See [train with a camera](#train-with-a-camera).

> [!NOTE]
> Try rays or a grid first. A picture is thousands of numbers, and the agent must learn what they mean before it can
> learn your game. A camera is also [slow in a finished game](#ship-an-agent-that-sees-pictures).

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

## Show a tile map in the grid

Put the `TileMapLayer` itself in a group. To tell kinds of tiles apart, use one layer for each kind:

```text
Level (Node2D)
├── Walls (TileMapLayer)   ← in the group "wall"
└── Water (TileMapLayer)   ← in the group "water"
```

The tiles need a physics layer with collision shapes, as for a character that bumps into them. When **Cell Size** is
the size of a tile and the two line up, each tile fills one cell and none beside it. A `GridMap` works the same way in 3D.

<details>
<summary><b>Read more:</b> what fills a cell</summary>

A cell counts as full when a collision shape reaches into it by a hundredth of a cell or more. The sensor reads collision
shapes, never what is drawn.

The nearest body above the sensor is left out. A second body or area of the agent, such as a hitbox, is seen: keep it out
of the groups, or on a layer that is not in the **Collision Mask**.

</details>

## Know what a grid costs

A grid costs time for each object in it, more than for each cell. These are the times for 100 sensors that decide in the same
tick, with 20 by 20 cells and two groups, on a laptop (Core Ultra 7 155H):

- 20 objects around each, in 2D: about 15 ms. In 3D: about 18 ms.
- A wall of tiles around each, in 2D: about 10 ms.
- Walls that are one 3D mesh around each: about 100 ms.

So in 3D, give walls box shapes rather than a mesh shape. A **Collision Mask** with only the layers you need leaves out the rest.

## Show how things move

One picture does not show where a ball is going. Raise **Stacked Frames** on the camera, and the agent sees its last pictures
too:

```text
Eye (RLCameraSensor2D)
    Color            Grayscale
    Stacked Frames   4
```

They are the pictures of its last decisions, not of the last frames, with the oldest first. At the start of an episode the first
picture fills every place. Four grayscale pictures are 4 numbers for each pixel, where one color picture is 3.

A grid sensor does not stack. Write the speed as a [value of its own](observations.md), or give the network
[memory](networks-and-layers.md#give-it-memory).

## Hide the agent's own body from its camera

A camera inside a body sees that body. Give the body a layer of its own, and turn that layer off in the camera:

```text
Mouse (CharacterBody2D)
├── Look (Sprite2D)               Visibility Layer: 2 only
└── Agent (RLAgent2D)
    └── Eye (RLCameraSensor2D)    Cull Mask: all but 2
```

In 3D the setting is **Layers** on each mesh of the body. The player still sees the body: a normal camera shows every layer.

> [!NOTE]
> Every body on that layer is hidden, also those of other agents. When agents must see each other, move the camera to
> the front of the body instead.

## Look at what the camera sees

`get_picture()` gives you the picture the agent saw at its last decision. Put this script on a `TextureRect` to show it in a
corner of the game:

<!-- snippet: sensors.camera_corner -->
```gdscript
extends TextureRect

@export var eye: RLCameraSensor2D


func _process(_delta: float) -> void:
	var picture := eye.get_picture()
	if picture != null:
		texture = ImageTexture.create_from_image(picture)
```
<!-- /snippet -->

It is null before the first decision and in a headless game. With **Stacked Frames** it is the newest picture. A small picture
looks blurry when it is enlarged: set the `TextureRect`'s **Texture > Filter** to **Nearest** to see its pixels.

## Train with a camera

Choose **Train**. Nothing is drawn without a window, so **Train headless** is greyed out for a scene with a camera, and
**Check scene** opens a window for it.

Such a run also stays in one process. With an [RLMultiProcess](multi-process.md) node it says `multiprocess.needs_rendering`
and trains without workers. Raise **Copies** on `RLArenaCopies` instead: all cameras are drawn together, once for each
decision. On a laptop with an RTX 4060, 100 cameras gave about 3,000 to 4,000 pictures a second in a small scene, and one
camera about 1,500 to 2,000.

On a computer without a screen, start the game inside a virtual display such as Xvfb, and leave `--headless` out.

<details>
<summary><b>Read more:</b> what a picture shows</summary>

A picture shows the game in the physics tick the agent decides in, also for bodies that moved in that tick and right after a
reset. It does not change with the size, the stretch mode or the anti-aliasing of the window.

The game itself does not notice the pictures. A `VisibleOnScreenNotifier2D` or `VisibleOnScreenNotifier3D` tells what the
player sees, never what a sensor sees, and so do the enablers. Windows, viewports and their cameras wait for the next frame. Two
limits follow:

- A `SubViewport` that is shown inside the world, such as a security screen, looks in the picture as it did in the last frame.
- With **Rendering > Driver > Threads > Thread Model** on **Separate**, which Godot calls experimental, a notifier may tell of
  something that came and went when a sensor looked.

Each agent that ends its episode draws one more picture, alone, for how the episode ended. Many episodes that end in the
same tick make that tick slower.

Heavy lighting costs each camera again. A training scene with no shadows draws faster.

</details>

## Ship an agent that sees pictures

A game with .NET runs the network in C#, as training does. A game without .NET, such as every web game, runs it in GDScript, where
image layers are slow. Measured for one decision, on a laptop:

- A 64 by 64 color picture, with two image layers of 16 and 32: about 0.1 ms in C#, 60 ms in GDScript.
- An 84 by 84 grayscale picture, with the same layers: about 0.15 ms in C#, 94 ms in GDScript.
- A 9 by 9 grid with two groups and `RLConvNetwork`: about 0.6 ms in GDScript.
- A 20 by 20 grid with two groups: about 5 ms in GDScript.

Each agent needs that time for each of its decisions. A game at 60 frames a second has 16 ms for everything, so without .NET the
pictures make the game stutter at each decision. Use a grid for an agent that must play on the web. A higher **Decision Period**
makes the stutters rarer, not shorter.

Measure yours before you train for long: train one update, then read **Decision cost** on the
[Models page](behaviors-and-models.md#look-inside-a-model). It is the time in GDScript.

<details>
<summary><b>Read more:</b> where the numbers come from</summary>

The pictures were timed in release exports for Linux, the grids in the editor's Godot, which is a little slower. All on a Core Ultra 7
155H. The time for drawing the picture is not in them. A .NET game needs about a tenth of a second to get its first model ready. That happens when
the agent enters the scene, or when you give it the model.

</details>

## Share slow work between sensors

Override `_prepare()` to ask for something that many sensors need. Here all mice smell one map of the maze:

<!-- snippet: sensors.shared_work -->
```gdscript
extends RLSensor2D

static var SMELL := RLObservationKey.scalar(&"smell", 0.0, 1.0)
@export var smell_map: SmellMap


func _prepare() -> void:
	smell_map.update_soon()


func _write(obs: RLObservationWriter) -> void:
	obs.add(SMELL, smell_map.strength_at(global_position))
```
<!-- /snippet -->

When agents decide, `_prepare()` runs on every sensor of all of them first, and then every `_write()`. So `update_soon()` only
marks the map as old, and the first `strength_at()` makes it anew, once for all.

In C#, override `Prepare()`.

<details>
<summary>The map</summary>

<!-- snippet: sensors.whole_smell_map -->
```gdscript
class_name SmellMap
extends Node2D
## How strong the cheese smells in every cell of the maze, worked out once for all mice that ask in the same moment.

const CELLS := 16
const CELL_SIZE := 32.0

@export var cheeses: Array[Node2D]

var times_made := 0

var _is_old := true
var _strength := PackedFloat32Array()


func update_soon() -> void:
	_is_old = true


func strength_at(place: Vector2) -> float:
	if _is_old:
		_make_map()
		_is_old = false
	var cell := (place / CELL_SIZE).floor().clamp(Vector2.ZERO, Vector2.ONE * (CELLS - 1))
	return _strength[int(cell.y) * CELLS + int(cell.x)]


func _make_map() -> void:
	times_made += 1
	_strength.resize(CELLS * CELLS)
	for i in _strength.size():
		@warning_ignore("integer_division")
		var middle := (Vector2(i % CELLS, i / CELLS) + Vector2(0.5, 0.5)) * CELL_SIZE
		var strongest := 0.0
		for cheese in cheeses:
			strongest = maxf(strongest, 1.0 / (1.0 + middle.distance_to(cheese.position) / CELL_SIZE))
		_strength[i] = strongest
```
<!-- /snippet -->

</details>

## Read drawn pixels yourself

A sensor that reads a picture the game draws must say so. Override `_needs_rendering()`:

<!-- snippet: sensors.needs_rendering -->
```gdscript
extends RLSensor

static var MINIMAP := RLObservationKey.image(&"minimap", 32, 32, 3)
@export var minimap: SubViewport


func _needs_rendering() -> bool:
	return true


func _write(obs: RLObservationWriter) -> void:
	var picture := minimap.get_texture().get_image()
	picture.convert(Image.FORMAT_RGBF)
	obs.add(MINIMAP, picture.get_data().to_float32_array())
```
<!-- /snippet -->

GodotRL then treats the scene like one with a camera sensor: it trains with a window and in one process. In C#, put
`[RequiresRendering]` (in `GodotRL.Observations`) on the class.

This `SubViewport` is 32 by 32 pixels, and its **Update Mode** is **Always**. An [image
key](observations.md#give-it-a-picture) takes the pixels as they are.

> [!NOTE]
> A viewport holds what was drawn last, which is older than the tick the agent decides in. Training runs many ticks
> between two drawn frames, so a picture can be many ticks old. Use a camera sensor when the picture must be up to date.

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

## The grid misses something

Turn **Debug Draw** on and look at which cells are filled. Then check, in this order:

- An `Area2D` or `Area3D` needs **Collide With Areas**.
- The layer of the body must be in the **Collision Mask**.
- The group must be on the body, the area or the `TileMapLayer` itself, not on its parent.
- In 3D, **Cell Height** must reach the thing.

Some things are seen one or two ticks late:

- an `AnimatableBody2D` or `AnimatableBody3D` that your code moves with **Sync To Physics** on, which is the default,
- a `TileMapLayer` that moves with **Use Kinematic Bodies** on,
- tiles or `GridMap` cells set in this tick,
- a shape added to a body that is already in the game.

A 3D mesh shape is not seen from inside it, behind all its faces. A `SoftBody3D` is never seen.

`grid.too_many_objects` means the grid covers 2048 objects or more. Make it smaller, or give what matters a layer of its own.

## The grid looks turned

Up in the grid is the sensor's forward direction, which is +X in 2D: to the right on the screen. The agent learns
the same either way. If your game's forward is up on the screen, rotate the sensor by -90 degrees.

The grid of a body that does not rotate stays still. Rotate the sensor in code, as [the rays](#turn-the-rays-with-the-player).

## The camera pictures are black

The game runs headless, and the log says `camera.no_rendering`. Start it with **Train**, or leave `--headless` out on the command
line. Training goes on with black pictures, so stop that run: the agent learns nothing from them.

If the log does not say so, look at what the camera sees: **Far** in 3D, **Zoom** in 2D, and the **Cull Mask**.

## Train headless is greyed out

Its tooltip says `A camera sensor sees nothing without a window. Use Train.` A sensor in the scene, or in the game that
`RLArenaCopies` copies, reads drawn pixels.

## The camera sees another arena

The copies of `RLArenaCopies` stand side by side in one world. Raise **Spacing** until the neighbors are out of the picture. In
3D, also lower **Far**: it is 4000 meters, and the camera sees that far. A wall around the arena works too.

## A change shows one picture late

In 2D, Godot draws a new sprite, another texture or a `queue_redraw()` at the end of the tick, after the agent has decided.
The next picture has it. Moving, showing, hiding and coloring (`modulate`) a node shows at once, if the node was visible
before. In 3D, new nodes show at once too.

To avoid the delay, keep the sprite in the scene, visible when the game starts, and hide it until you need it.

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

**Functions you call**

- `get_picture() -> Image`: The picture the agent saw at its last decision, to show it to a person. With stacked frames it is the newest one.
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

**Functions you call**

- `get_picture() -> Image`: The picture the agent saw at its last decision, to show it to a person. With stacked frames it is the newest one.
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
