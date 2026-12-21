# 4. Actions

In this chapter you decide what an agent can do. You declare choices, on/off switches and ranges, read what the agent
chose, and forbid choices that make no sense at that moment.

An action is what the agent does with a decision. It is a set of values the agent picks each time it decides: which move
to make, how hard to push, whether to press a button. Your game then carries them out.

## What you'll build

A runner that picks up a coin. It has three actions: a direction to move in (a range), a gait, walk or run (a choice),
and a grab (an on/off switch). Running costs stamina, so the agent may not run when its stamina is empty. It may not
grab unless the coin is within reach.

```text
Runner (Node2D)
├── Field (ColorRect)
├── Coin (Node2D)
│   └── Look (Sprite2D)
└── Body (CharacterBody2D)
    ├── Shape (CollisionShape2D)
    ├── Look (Sprite2D)
    └── Agent (RLAgent2D)
```

## Before you start

You need an agent and a behavior, as in [Agents](02-agents.md). The runner sees an arrow to the coin and its stamina,
declared as in [Observations and sensors](03-observations-and-sensors.md).

## Steps

### 1. Declare the actions

An agent's actions are the fields of one class that extends `RLActionSet`. Put the class inside the agent script, and
keep one instance of it in a variable. The agent finds the set by its type, so the variable can have any name. This is
the runner's:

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

After every decision, GodotRL writes what the agent chose into these fields. Every decision gives a value for every
field. An agent with no action set, or with two, reports an error (`schema.missing_member`,
`schema.ambiguous_member`).

There are two kinds of fields:

- A **discrete** field picks one of a few options: a move, a weapon, a switch.
- A **continuous** field picks a number inside a range: a speed, an angle, a direction.

One set may hold both kinds.

### 2. Pick the form of each field

A field takes one of these forms. This set has one of each:

<!-- snippet: actions.forms -->
```gdscript
var jump := false
var stance: Stance = Stance.LOW
@export_range(0.0, 1.0) var power := 0.0
var move := Vector2.ZERO
@export_custom(PROPERTY_HINT_RANGE, "-2,2") var lean := Vector2.ZERO

var weapon := WeaponChoice.new()
var armor := RLChoice.from_enum(Armor)
var spell := RLChoice.new(4)
var block := RLToggle.new()
var aim := RLRange.new(-TURN, TURN)
var steer := RLRange2.new(-TURN, TURN)
```
<!-- /snippet -->

The first five are plain variables: you read the variable itself. Start with these. In the table, `forms` is an
instance of the set:

| Field | Kind | You read it as |
|---|---|---|
| `var jump := false` | discrete, off or on | `forms.jump`, a `bool` |
| `var stance: Stance = Stance.LOW` | discrete, one option per member | `forms.stance`, a `Stance` |
| `@export_range(0.0, 1.0) var power := 0.0` | continuous, one value | `forms.power`, a `float` |
| `var move := Vector2.ZERO` | continuous, two values, each -1 to 1 | `forms.move`, a `Vector2` |
| `@export_custom(PROPERTY_HINT_RANGE, "-2,2") var lean := Vector2.ZERO` | continuous, two values, each -2 to 2 | `forms.lean`, a `Vector2` |

A `Vector3` works like a `Vector2`, with three values. Godot does not allow `@export_range` on a vector, so a vector
with another range than -1 to 1 uses `@export_custom`.

The others are objects: you read their `value`. Use a choice or a toggle when you want to forbid options with a mask
(step 4). Use a range object when the range comes from a constant:

| Field | Kind | You read it as | Has a mask |
|---|---|---|---|
| `WeaponChoice.new()` | discrete, one option per member | `forms.weapon.value`, a `Weapon` | yes |
| `RLChoice.from_enum(Armor)` | discrete, one option per member | `forms.armor.value`, the member's number (an `int`) | yes |
| `RLChoice.new(4)` | discrete, four numbered options | `forms.spell.value`, a number from 0 to 3 | yes |
| `RLToggle.new()` | discrete, off or on | `forms.block.value`, a `bool` | yes |
| `RLRange.new(-TURN, TURN)` | continuous, one value | `forms.aim.value`, a `float` | no |
| `RLRange2.new(-TURN, TURN)` | continuous, two values | `forms.steer.value`, a `Vector2` | no |

`RLRange3` is the three-value form. The range is read once, so changing it while the game runs does nothing.

`WeaponChoice` is a small class of your own. It extends `RLEnumChoice` and declares `value` with the type of your enum. To
start from another option, give it one: `var value: Weapon = Weapon.BOW`.

<!-- snippet: actions.enum_choice -->
```gdscript
class WeaponChoice:
	extends RLEnumChoice
	var value: Weapon
```
<!-- /snippet -->

`RLChoice.from_enum()` needs no class, but its `value` is an `int`. You can compare it with a member
(`forms.armor.value == Armor.PLATE`). Godot warns when you put it in a variable of the enum's type
without a cast.

A float field without a range is an error (`schema.missing_range`). So is any other type of field
(`schema.unsupported_field`), and an `RLEnumChoice` whose `value` is not an enum (`schema.enum_choice_without_enum`).

An enum choice takes its option names from the member names, written in lowercase (`SWORD` is `sword`). The editor and the
model show these names. A plain choice has no names, only numbers.

A continuous value never leaves its range, however the policy picks it. The range of a vector is a square:
each axis of `move` is -1 to 1, so a diagonal move is longer than 1. The runner trims it with `limit_length(1.0)` in the
next step.

### 3. Carry out the actions

`_on_actions()` is where the game does what the agent chose. Read each field from the set:

<!-- snippet: actions.on_actions -->
```gdscript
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
```
<!-- /snippet -->

Note three things:

- **Repeat Actions.** With **Repeat Actions** on (the default), `_on_actions()` runs on every physics tick, not only when
  the agent decided. The fields keep the values of the last decision in between ([Agents](02-agents.md#7-choose-how-often-an-agent-decides)).
  A one-shot action, such as the grab, must be used up: the runner sets `act.grab.value` back to `false` when it grabs.
- **The reward.** The step reward and the end of the episode are in the same function, because the actions change the
  game. [Rewards and episodes](05-rewards-and-episodes.md) explains them.
- **Names.** You read the fields by the names you gave them. The model remembers these names (step 6).

### 4. Forbid actions with a mask

Some actions make no sense at a given moment. The runner cannot run without stamina, and it cannot grab a coin that is
out of reach. You could punish the agent each time it tries, but it would have to learn the rule first. A mask tells it
the rule: it forbids options for one decision, and the agent never picks them.

Override `_write_action_mask()`. GodotRL clears every mask before each decision and then calls it:

<!-- snippet: actions.mask -->
```gdscript
func _write_action_mask() -> void:
	act.gait.forbid_if(stamina <= 0.0, Gait.RUN)
	act.grab.forbid_if(_distance_to_coin() > GRAB_DISTANCE)
```
<!-- /snippet -->

- `choice.forbid(option)` forbids one option of a choice. For an enum choice, the option is the member. For
  `RLChoice.new(n)`, it is a number from 0 to n - 1.
- `choice.forbid_if(condition, option)` forbids it when the condition is true.
- `toggle.forbid_if(condition)` forbids "on" for an `RLToggle`.

Only choices (`RLChoice`, `RLEnumChoice`) and `RLToggle` have masks. The plain variables and the ranges have none.

The mask holds in every mode. In Train mode the agent picks among the allowed options. In Inference mode the trained
policy does too. In Heuristic mode, if `_heuristic()` asks for a forbidden option, the agent uses the nearest allowed
one and warns once (`agent.heuristic_choice_forbidden`).

Leave at least one option allowed in every choice. If you forbid all of them, the agent reports
`agent.all_choices_forbidden` and does not decide.

### 5. Play it yourself

`_heuristic()` fills the action set from the keyboard, so you can test the game before training. It writes the same
fields the policy would:

<!-- snippet: actions.heuristic -->
```gdscript
func _heuristic() -> void:
	act.move = Input.get_vector(&"ui_left", &"ui_right", &"ui_up", &"ui_down")
	act.gait.value = Gait.RUN if Input.is_key_pressed(KEY_SHIFT) else Gait.WALK
	act.grab.value = Input.is_action_pressed(&"ui_accept")
```
<!-- /snippet -->

Set the behavior's **Mode** to **Heuristic** and run `runner.tscn`. The arrow keys move the runner, **Shift** runs and
**Enter** grabs. With empty stamina, **Shift** has no effect. Far from the coin, **Enter** has none either.

### 6. Check and train

- **The Inspector.** Select the behavior or the agent. **What the agents send** shows the actions it read from the
  script:

  ```text
  actions: move (2 values, -1 … 1) · gait (2, masked) · grab (2, masked)
  ```

  `masked` appears when the script has `_write_action_mask()`.
- **The Agent dock.** While the game runs, the **Actions** part of the **Agent** tab shows what the agent chose at its
  last decision (here `LEFT`, from a sample agent), and lets you step or end the episode by hand
  ([Watching training](08-watching-training.md#5-debug-one-agent-in-the-agent-dock)).

  ![The Actions part of the Agent dock: the name and value of each action, with Continue, Step once and End episode (shown for a sample agent)](images/04-agent-dock-actions.png)

- **The scene check.** **Train > Check scene** counts the action branches. A branch is one field of the set. For the
  runner it says `3 action branches (2, 2, 2)`: the move has two values, the other two have two options each.
- **The algorithm.** PPO and A2C train discrete and continuous actions, alone or together. SAC trains continuous actions
  only. An agent with a choice or a toggle under SAC reports `algorithm.unsupported_actions`. [Training](06-training.md)
  explains how to pick the algorithm.

A trained model remembers every action by its name, its kind and its size. An agent plays a model only when its fields
match: the same names, the same kinds, the same sizes. If you rename `gait` or add a field, the model is refused
(`binding.missing_branch`, `binding.branch_count`, `binding.branch_kind`) and you train again. A continuous range that
changed only plays rescaled, with a warning (`binding.range_rescaled`). [Troubleshooting](12-troubleshooting.md#binding)
explains each of these codes.

## What you see

- Run `runner.tscn` in Heuristic mode: the runner follows the arrow keys, moves twice as fast with **Shift**, and the
  stamina empties after about four seconds of running, when **Shift** stops having an effect.
- **What the agents send** lists `move`, `gait` and `grab`, the last two as masked.
- A training run of the runner's training scene writes a model whose actions are `move`, `gait` and `grab`, in that order.

## Next

- [Rewards and episodes](05-rewards-and-episodes.md): what pays, and when an attempt starts and ends.
- [Training](06-training.md): the Academy, the algorithm and the Train menu.
- [Observations and sensors](03-observations-and-sensors.md): what the agent sees when it picks these actions.
