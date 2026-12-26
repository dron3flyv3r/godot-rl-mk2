# Ship a model

Put your trained coin chaser into a finished game, with an easy and a hard opponent.

<!-- snippet: shipping.switch -->
```gdscript
func play_as_rookie() -> void:
	behavior.model = rookie


func play_as_expert() -> void:
	behavior.model = expert
```
<!-- /snippet -->

**Steps:** [make the play scene](#make-the-play-scene) · [get the model](#get-the-model-into-your-project) · [add easy and hard](#add-easy-and-hard) · [load a download](#load-a-downloaded-model) · [check the rate](#check-the-decision-rate) · [many agents](#many-agents-in-one-scene) · [ship](#ship-it)

## What you'll build

```text
CoinPlay (Node2D)
├── Field (ColorRect)
├── Coin (Node2D)
├── Player (CharacterBody2D)
│   └── Agent (RLAgent2D)        CoinAgent, Behavior: coin_player.tres, Max Decisions: 100
└── Difficulty (Node)            coin_difficulty.gd
```

The scene has no `RLAcademy`: it only plays. You need a trained run of [Your first agent](first-agent.md).

## Make the play scene

Copy your game scene, without the training nodes. Save a new `RLBehavior` as `coin_player.tres`, set its **Decision
Period** to 4, as in training, and give it to the agent.

## Get the model into your project

On the **Runs** page, click your run, then **Use Model…**. Choose **Best model** and the behavior `coin_player.tres`,
and confirm. The behavior now reads:

```text
coin_player.tres (RLBehavior)
├── Mode: Inference
├── Model: coin_chaser.rlmodel
└── Decision Period: 4
```

The file name of your model may differ. Run the scene with **F6**: the agent walks to the coin at normal speed. In the
tested example it finds it in at least 80% of the episodes. See
[use a trained model](../systems/behaviors-and-models.md#use-a-trained-model).

## Add easy and hard

Add a `Node` named `Difficulty` to the play scene. Attach a new script to it, `coin_difficulty.gd`, that extends `Node`
and holds two models:

<!-- snippet: shipping.models -->
```gdscript
@export var behavior: RLBehavior
@export var rookie: RLModel
@export var expert: RLModel
```
<!-- /snippet -->

Add a function for each:

<!-- snippet: shipping.switch -->
```gdscript
func play_as_rookie() -> void:
	behavior.model = rookie


func play_as_expert() -> void:
	behavior.model = expert
```
<!-- /snippet -->

And call them from the keys 1 and 2:

<!-- snippet: shipping.keys -->
```gdscript
func _unhandled_key_input(event: InputEvent) -> void:
	if event is InputEventKey and event.pressed:
		if event.keycode == KEY_1:
			play_as_rookie()
		if event.keycode == KEY_2:
			play_as_expert()
```
<!-- /snippet -->

You need a weak model for **Rookie**. Train the training scene again and stop it after a few updates. Choose **Project >
Open User Data Folder**, open `runs` and then the folder of that run, and copy its `model.rlmodel` into your project as
`coin_rookie.rlmodel`. In the Inspector of `Difficulty`, set **Behavior** to `coin_player.tres`, **Rookie** to that file
and **Expert** to your best model.

The change reaches every agent that uses the behavior, while the game plays. In the example the rookie finds the coin in
fewer than 60% of the episodes, and the expert in at least 80%.

## Load a downloaded model

A player can bring a model file of their own. Read it, log what is wrong with it, and keep the old one if it fails:

<!-- snippet: shipping.load_file -->
```gdscript
func play_downloaded(path: String) -> bool:
	var problems: Array[RLDiagnostic] = []
	var model := RLModel.load_file(path, problems)
	for problem in problems:
		RLLog.report(problem)
	if model == null:
		return false
	behavior.model = model
	return true
```
<!-- /snippet -->

See [load a player's model file](../systems/behaviors-and-models.md#load-a-players-model-file).

## Check the decision rate

The model learned to decide every 4 physics ticks. Ask whether the behavior still does:

<!-- snippet: shipping.mismatch -->
```gdscript
func warning_for(model: RLModel) -> RLDiagnostic:
	if model.header.training == null:
		return null
	return model.header.training.mismatch_with(behavior.decision_period, model.resource_path)
```
<!-- /snippet -->

`null` means it matches. For a behavior that decides **On Request**, pass `true` as the third argument. At another rate the agent also warns by itself, once per model:

```text
WARNING: GodotRL: res://models/coin_chaser.rlmodel: The model was trained deciding every 4 physics tick(s); this agent decides every 1 physics tick(s), so it may act poorly. [model.decision_period_differs]
```

See [keep the decision rate](../systems/behaviors-and-models.md#keep-the-decision-rate).

## Many agents in one scene

Agents that begin an episode together also decide together: with a **Decision Period** of 4, one tick does all the work
and the next three do none. With many agents, players can feel that as a stutter. Let the agents take turns:

<!-- snippet: shipping.spread -->
```gdscript
func take_turns_deciding() -> void:
	behavior.spread_decisions = true
```
<!-- /snippet -->

Or turn on **Spread Decisions** on the behavior in the Inspector. It is off by default. Each agent still decides every 4
ticks, but its first decision in an episode waits up to 3 ticks for its turn, and it does nothing until then. Leave it off
where agents must react in the same tick, such as a duel. It does nothing with a **Decision Period** of 1, and training
ignores it.

Without .NET, as on the web, an agent that sees through a grid or a camera needs much more time for one decision, and taking turns does
not shorten that. Check it before you ship: [ship an agent that sees pictures](../systems/sensors.md#ship-an-agent-that-sees-pictures).

## Ship it

A desktop game needs nothing extra: export it as usual. Players install no .NET: the export of the .NET editor carries it along, and the
standard editor's plays models in GDScript.

For a web game, choose **Project > Tools > GodotRL: Export without .NET…** and pick your **Web** preset. The game's own code must be
GDScript, as it is here. Add your training scene to the preset's exclude filter. See [ship your game, also to the web](../systems/behaviors-and-models.md#ship-your-game-also-to-the-web).

## What you see

- The behavior shows **Mode: Inference** and your model.
- The play scene runs at normal speed. Press 1 for the rookie and 2 for the expert: how well the agent plays changes.
- The [Models page](../systems/behaviors-and-models.md#look-inside-a-model) lists your models and marks a behavior that
  decides at another rate.

<details>
<summary>The whole difficulty script</summary>

It also holds the functions of the next two steps.

<!-- snippet: shipping.whole_difficulty -->
```gdscript
class_name CoinDifficulty
extends Node

@export var behavior: RLBehavior
@export var rookie: RLModel
@export var expert: RLModel


func play_as_rookie() -> void:
	behavior.model = rookie


func play_as_expert() -> void:
	behavior.model = expert


func _unhandled_key_input(event: InputEvent) -> void:
	if event is InputEventKey and event.pressed:
		if event.keycode == KEY_1:
			play_as_rookie()
		if event.keycode == KEY_2:
			play_as_expert()


func play_downloaded(path: String) -> bool:
	var problems: Array[RLDiagnostic] = []
	var model := RLModel.load_file(path, problems)
	for problem in problems:
		RLLog.report(problem)
	if model == null:
		return false
	behavior.model = model
	return true


func warning_for(model: RLModel) -> RLDiagnostic:
	if model.header.training == null:
		return null
	return model.header.training.mismatch_with(behavior.decision_period, model.resource_path)


func take_turns_deciding() -> void:
	behavior.spread_decisions = true
```
<!-- /snippet -->

</details>

---

**Next:** [Behaviors and models](../systems/behaviors-and-models.md) · [Teach in lessons](teach-in-lessons.md)
