# Actions

An **action set** lists what your agent can do. The agent picks a value for each variable, and your game carries it out.

<!-- snippet: actions.actions -->
```gdscript
class Actions:
	extends RLActionSet
	var move := Vector2.ZERO
	var gait := RLChoice.from_enum(Gait)
	var grab := RLToggle.new()


var act := Actions.new()
```
<!-- /snippet -->

**On this page you will learn how to:**

- **Basic:** [declare the actions](#declare-the-actions) · [pick a field type](#pick-a-field-type) · [use action objects](#use-action-objects) · [carry them out](#carry-them-out) · [forbid a choice](#forbid-a-choice) · [play it yourself](#play-it-yourself)
- **Advanced:** [choose the head of a field](#choose-the-head-of-a-field)
- **Fix a problem:** [a number is refused](#a-float-field-is-refused) · [one press acts many times](#one-press-acts-many-times) · [a key does something else](#a-key-does-something-else) · [the agent stops deciding](#the-agent-stops-deciding) · [a model is refused](#a-trained-model-is-refused)
- **Look up:** [reference](#reference) · [the complete example](#the-complete-example)

---

# Basic

## Declare the actions

Write a class that extends `RLActionSet` inside your agent script, and keep one instance of it on the agent:

<!-- snippet: actions.actions -->
```gdscript
class Actions:
	extends RLActionSet
	var move := Vector2.ZERO
	var gait := RLChoice.from_enum(Gait)
	var grab := RLToggle.new()


var act := Actions.new()
```
<!-- /snippet -->

Each time the agent makes a **decision** (one moment when it picks its actions), GodotRL writes the chosen values into these
variables. You can name the set and its variable as you like.

Select the agent and find **What the agents send** in the Inspector: it lists each action it read from the script, and
marks choices as `masked` when the script forbids options.

> [!NOTE]
> Every variable of the class is an action. Start a name with `_` to keep a helper variable in the class.

## Pick a field type

Start with plain variables:

<!-- snippet: actions.plain_fields -->
```gdscript
var jump := false
var stance: Stance = Stance.LOW
@export_range(0.0, 1.0) var power := 0.0
var move := Vector2.ZERO
@export_custom(PROPERTY_HINT_RANGE, "-2,2") var lean := Vector2.ZERO
```
<!-- /snippet -->

A `bool` or an enum is a choice between options. A `float` or a vector is a number in a range. One set can hold both.

A float needs `@export_range`. A `Vector2` or `Vector3` goes from -1 to 1 on each axis, unless `@export_custom` gives it
another range.

Each axis of a vector has the range on its own, so the range of `move` is a square: a diagonal is longer than 1. Use
`limit_length(1.0)` when a diagonal must not be faster.

<details>
<summary><b>Read more:</b> what a range promises</summary>

A value stays inside its range, whether training, a model or your keyboard picks it.

Any other type of variable is refused (`schema.unsupported_field`).

PPO and A2C train choices and numbers, alone or together. SAC trains numbers only: an agent with a choice or a toggle is
refused under SAC (`algorithm.unsupported_actions`).

</details>

## Use action objects

Use an object instead of a plain variable when you want to forbid options or take a range from a constant:

<!-- snippet: actions.choice_fields -->
```gdscript
var weapon := WeaponChoice.new()
var armor := RLChoice.from_enum(Armor)
var spell := RLChoice.new(4)
var block := RLToggle.new()
```
<!-- /snippet -->

`RLToggle` is off or on. `RLChoice.new(4)` has four numbered options. `RLChoice.from_enum()` has one option for each enum member,
and you read its `value` as an `int`.

`WeaponChoice` is a class you write, so that `value` has the type of your enum:

<!-- snippet: actions.enum_choice -->
```gdscript
class WeaponChoice:
	extends RLEnumChoice
	var value: Weapon
```
<!-- /snippet -->

A range object takes its two ends as numbers:

<!-- snippet: actions.range_fields -->
```gdscript
var aim := RLRange.new(-TURN, TURN)
var steer := RLRange2.new(-TURN, TURN)
```
<!-- /snippet -->

`RLRange` gives a `float`, `RLRange2` a `Vector2` and `RLRange3` a `Vector3`. You read all of these objects through `value`.

<details>
<summary><b>Read more:</b> option names, start values and ranges</summary>

An enum's options are named after its members, in lowercase (`SWORD` is `sword`). The editor and the model show these
names. `RLChoice.new(4)` has numbers only.

To start from another option, give `value` one: `var value: Weapon = Weapon.BOW`. An `RLEnumChoice` whose `value` is not
typed as an enum is refused (`schema.enum_choice_without_enum`).

A range object's two ends are read once, so changing them while the game runs does nothing.

</details>

## Carry them out

Override `_on_actions()` and read the variables:

<!-- snippet: actions.move -->
```gdscript
func _on_actions() -> void:
	var running := act.gait.value == Gait.RUN
	runner.velocity = act.move.limit_length(1.0) * (RUN_SPEED if running else WALK_SPEED)
	runner.move_and_slide()
```
<!-- /snippet -->

A plain variable is read by its name, an object through `value`.

With **Repeat Actions** on (the default), this runs on every physics tick, with the same values until the next decision. See
[Agents](agents.md).

## Forbid a choice

Override `_write_action_mask()` to rule out options that make no sense right now:

<!-- snippet: actions.mask -->
```gdscript
func _write_action_mask() -> void:
	act.gait.forbid_if(stamina <= 0.0, Gait.RUN)
	act.grab.forbid_if(_distance_to_coin() > GRAB_DISTANCE)
```
<!-- /snippet -->

This is a **mask**: the agent cannot pick what it forbids, whether it is training or playing a model. It is cleared before
every decision, so forbid again each time.

Only `RLChoice`, `RLEnumChoice` and `RLToggle` have a mask. Plain variables and ranges have none.

> [!WARNING]
> Leave at least one option allowed in every choice.

<details>
<summary><b>Read more:</b> why not a penalty instead?</summary>

With a penalty, the agent has to try the useless action many times to learn that it is useless. A mask tells it the rule from
the start, and a trained model follows the same rule in your finished game.

</details>

## Play it yourself

Override `_heuristic()` to fill the action set from the keyboard, so you can test the game before training:

<!-- snippet: actions.heuristic -->
```gdscript
func _heuristic() -> void:
	act.move = Input.get_vector(&"ui_left", &"ui_right", &"ui_up", &"ui_down")
	act.gait.value = Gait.RUN if Input.is_key_pressed(KEY_SHIFT) else Gait.WALK
	act.grab.value = Input.is_action_pressed(&"ui_accept")
```
<!-- /snippet -->

It runs when the behavior's **Mode** is **Heuristic**. The **behavior** is the resource that holds an agent's settings, see
[Behaviors and models](behaviors-and-models.md).

> [!WARNING]
> Set every field every time, or a field keeps its last value. `_heuristic()` runs only at decisions, so
> `is_action_just_pressed()` can miss a press when the **Decision Period** is above 1.

---

# Advanced

## Choose the head of a field

A **head** is the part of the network that turns its output into one action. Override `_rl_head_for()` in your action set class,
not on the agent, to pick one by field name:

<!-- snippet: actions.head -->
```gdscript
class Actions:
	extends RLActionSet
	const TanhGaussian := preload("res://addons/godot_rl/runtime/inference/heads/tanh_gaussian_head.gd")
	var move := Vector2.ZERO

	func _rl_head_for(field: StringName) -> Script:
		return TanhGaussian if field == &"move" else null
```
<!-- /snippet -->

`null` keeps the default. A misspelled field name matches nothing, and that field keeps its default without a warning. Here `move` uses `tanh_gaussian`, which squashes its output smoothly into the range. The default for
a range, `gaussian`, cuts off whatever falls outside it.

A choice or a toggle uses `categorical`. SAC needs `tanh_gaussian` and picks it itself, so with SAC leave the head alone:
asking for `gaussian` is an error (`actions.head_lacks_caps`).

<details>
<summary><b>Read more:</b> the three built-in heads and your own</summary>

The built-in scripts are `categorical_head.gd`, `gaussian_head.gd` and `tanh_gaussian_head.gd` in
`res://addons/godot_rl/runtime/inference/heads/`. The action set is read once per script, so the choice cannot change while
the game runs.

A head of your own has two halves with the same id: a C# `ActionHeadKind`, which training uses, and a GDScript
`RLHeadKernel`, which plays the model. See [Networks and layers](networks-and-layers.md).

</details>

---

# Fix a problem

## The agent has no action set

The error is `schema.missing_member`: no variable of the agent holds an instance of your `RLActionSet` class. With two, the
error is `schema.ambiguous_member`: keep one.

## A float field is refused

The error is `schema.missing_range`. A float has no range of its own.

❌ **Wrong**

<!-- snippet: actions.float_without_range -->
```gdscript
var move := Vector2.ZERO
var power := 0.0
```
<!-- /snippet -->

✅ **Right**

<!-- snippet: actions.float_with_range -->
```gdscript
var move := Vector2.ZERO
@export_range(0.0, 1.0) var power := 0.0
```
<!-- /snippet -->

## One press acts many times

**Repeat Actions** runs `_on_actions()` on every tick until the next decision. Use up a one-time action yourself:

<!-- snippet: actions.grab_once -->
```gdscript
if act.grab.value:
	act.grab.value = false
	add_reward(1.0, GRABBED)
	end_episode(RL.EpisodeResult.SUCCESS)
```
<!-- /snippet -->

## A key does something else

The warning is `agent.heuristic_choice_forbidden`: `_heuristic()` asked for an option the mask forbids, so the agent used the
nearest allowed one. It warns once.

## The agent stops deciding

The error is `agent.all_choices_forbidden`: your mask left a choice with no option. Keep one that is always allowed, such as
"do nothing".

## A trained model is refused

A model remembers each action's name, type and number of values, and the names of a choice's options in their order. After you
rename, add or remove a field, or rename, reorder, add or remove the members of its enum, you get a `binding.` error. Train again, or go back to the old actions.

Another range for the same field only warns (`binding.range_rescaled`), and the values are stretched to fit.

> [!WARNING]
> Numbered options (`RLChoice.new(4)`) have no names to compare. When you change what a number means, the old model still loads
> and picks the wrong options.

---

# Reference

## The action set

<!-- api: RLActionSet -->
**Functions you override**

- `_rl_head_for(field: StringName) -> Script`: Override to choose the head of a field: the part that turns the network's output into that action. Return the head's script, or null for the default.

**Functions you call**

- `set_values(values: PackedFloat32Array, offset := 0)`: Fills the fields from a list of numbers, in the order the fields are declared, starting at `offset`. A choice or a toggle takes the number of its option, counted from 0.
- `get_values() -> PackedFloat32Array`: The fields as one list of numbers, in the order the fields are declared. The next call reuses the same array.
<!-- /api -->

## Choices

`RLChoice`:

<!-- api: RLChoice -->
**Create**

- `new(count := 2, labels := PackedStringArray())`: A choice between `count_` numbered options. `labels_` can name them for the model and the debugging tools.

**Properties**

- `value`: The option the agent chose: its number from 0, or for `from_enum()` the enum member's value.

**Functions you call**

- `from_enum(members: Dictionary) -> RLChoice`: A choice with one option for each member of an enum: `RLChoice.from_enum(Move)`. `value` then holds a member.
<!-- /api -->

`RLToggle`:

<!-- api: RLToggle -->
**Properties**

- `value`: True when the agent chose "on".

**Functions you call**

- `forbid_if(condition: bool)`: The agent cannot choose "on" at its next decision, when `condition` is true. Call it in `_write_action_mask()`.
<!-- /api -->

`RLEnumChoice` adds nothing to call: you extend it and declare `value`.

<!-- api: RLEnumChoice -->
Everything it has comes from `RLChoiceHandle`.
<!-- /api -->

`RLChoiceHandle` is what `RLChoice` and `RLEnumChoice` share:

<!-- api: RLChoiceHandle -->
**Properties**

- `count`: How many options there are.
- `labels`: The name of each option; empty for numbered options.
- `values`: The enum value of each option; empty when option 0 is the value 0, option 1 the value 1 and so on.

**Functions you call**

- `forbid(choice: int)`: The agent cannot pick this option at its next decision. Call it in `_write_action_mask()`.
- `forbid_if(condition: bool, choice: int)`: `forbid()`, when `condition` is true.
- `is_allowed(choice: int) -> bool`: Whether the mask still allows the option.
- `index_of(choice: int) -> int`: The position of an option, counted from 0; -1 for a value the enum does not have. Numbered options give back the number.
- `value_at(index: int) -> int`: The value of the option at a position, counted from 0.
<!-- /api -->

## Ranges

`RLRange`:

<!-- api: RLRange -->
**Properties**

- `value`: The number the agent chose, between `low` and `high`.
<!-- /api -->

`RLRange2`:

<!-- api: RLRange2 -->
**Properties**

- `value`: The vector the agent chose; each axis is between `low` and `high`.
<!-- /api -->

`RLRange3`:

<!-- api: RLRange3 -->
**Properties**

- `value`: The vector the agent chose; each axis is between `low` and `high`.
<!-- /api -->

`RLRangeHandle` is what the three share:

<!-- api: RLRangeHandle -->
**Create**

- `new(low := -1.0, high := 1.0)`: The two ends of the range. You call it on `RLRange`, `RLRange2` or `RLRange3`, as in `RLRange2.new(-2.0, 2.0)`.

**Properties**

- `low`: The lowest value the agent can choose.
- `high`: The highest value the agent can choose.
<!-- /api -->

## The base of the action objects

`RLActionHandle` is the class that all choice, toggle and range objects extend. It has nothing you call.

<!-- api: RLActionHandle -->
Everything it has comes from `RefCounted`.
<!-- /api -->

## The complete example

A runner that moves, walks or runs, and grabs a coin.

<details>
<summary>The agent, under the runner's body</summary>

<!-- snippet: actions.whole_runner -->
```gdscript
class_name RunnerAgent
extends RLAgent2D

enum Gait { WALK, RUN }

const FIELD_SIZE := 400.0
const WALK_SPEED := 100.0
const RUN_SPEED := 200.0
const GRAB_DISTANCE := 24.0
const RUN_COST := 0.004
const REST_GAIN := 0.002

static var TO_COIN := RLObservationKey.vector2(&"to_coin", -FIELD_SIZE, FIELD_SIZE)
static var STAMINA := RLObservationKey.scalar(&"stamina", 0.0, 1.0)
static var CLOSER := RLRewardSource.named(&"closer")
static var GRABBED := RLRewardSource.named(&"grabbed")

class Actions:
	extends RLActionSet
	var move := Vector2.ZERO
	var gait := RLChoice.from_enum(Gait)
	var grab := RLToggle.new()


var act := Actions.new()

@export var coin: Node2D

@onready var runner := get_parent() as CharacterBody2D
@onready var rng := RL.rng_for(self)
var stamina := 1.0
var distance := 0.0


func _on_episode_begin() -> void:
	runner.position = _random_spot()
	coin.position = _random_spot()
	stamina = 1.0
	distance = _distance_to_coin()


func _collect_observations(obs: RLObservationWriter) -> void:
	obs.add(TO_COIN, coin.position - runner.position)
	obs.add(STAMINA, stamina)


func _write_action_mask() -> void:
	act.gait.forbid_if(stamina <= 0.0, Gait.RUN)
	act.grab.forbid_if(_distance_to_coin() > GRAB_DISTANCE)


func _on_actions() -> void:
	var running := act.gait.value == Gait.RUN
	runner.velocity = act.move.limit_length(1.0) * (RUN_SPEED if running else WALK_SPEED)
	runner.move_and_slide()
	stamina = clampf((stamina - RUN_COST) if running else (stamina + REST_GAIN), 0.0, 1.0)
	var new_distance := _distance_to_coin()
	add_reward((distance - new_distance) / FIELD_SIZE, CLOSER)
	distance = new_distance
	if act.grab.value:
		act.grab.value = false
		add_reward(1.0, GRABBED)
		end_episode(RL.EpisodeResult.SUCCESS)


func _heuristic() -> void:
	act.move = Input.get_vector(&"ui_left", &"ui_right", &"ui_up", &"ui_down")
	act.gait.value = Gait.RUN if Input.is_key_pressed(KEY_SHIFT) else Gait.WALK
	act.grab.value = Input.is_action_pressed(&"ui_accept")


func _distance_to_coin() -> float:
	return runner.position.distance_to(coin.position)


func _random_spot() -> Vector2:
	return Vector2(rng.randf_range(0.0, FIELD_SIZE), rng.randf_range(0.0, FIELD_SIZE))
```
<!-- /snippet -->

</details>

---

**Next:** [Rewards](rewards.md) · [Observations](observations.md) · [Algorithms](algorithms.md)
