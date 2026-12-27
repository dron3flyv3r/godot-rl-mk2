class_name RLAcademy
extends Node
## Trains the agents in its scene and writes each run to a folder.
##
## One training session per behavior, until total_steps, a stop condition child such as RLStopAtReward, or
## stop_training(). When a session ends, its agents play the model it wrote. Children that are RLAcademyModule nodes add
## to training (a curriculum, stop conditions).
## Training runs in C#: the Academy makes the engine (AcademyRunner.cs) its first child when it enters
## the tree. Without .NET it does nothing, and the agents play as their behaviors say; in the editor it reports
## academy.needs_dotnet once.

const AcademyContract := preload("res://addons/godot_rl/runtime/training/academy_contract.gd")
const RLAcademyStatus := preload("res://addons/godot_rl/runtime/training/academy_status.gd")
## Error: The scene has an RLAcademy, but this Godot build has no .NET, so nothing trains; the agents play as their
## behaviors say.
## Fix: Train in the .NET build of Godot with the C# project built (the Build button). A game that only plays a model
## needs no Academy.
const NEEDS_DOTNET := &"academy.needs_dotnet"

## When the game quits after training ended: NEVER, HEADLESS (only without a window) or ALWAYS. It quits only when the
## Academy is part of the main scene.
enum QuitWhen { NEVER, HEADLESS, ALWAYS }

## A behavior finished policy update `update`. `reward` is the mean reward of its recent episodes.
signal update_finished(behavior: RLBehavior, update: int, reward: float)
## A behavior finished training. `run_folder` holds its model.rlmodel, checkpoints and charts.
signal training_finished(behavior: RLBehavior, run_folder: String)
## A curriculum moved a behavior to lesson `lesson`, counted from 0.
signal lesson_changed(behavior: RLBehavior, lesson: int)

## How many steps each behavior trains for. A step is one decision of one agent.
@export_range(1, 1_000_000_000, 1, "or_greater", "suffix:steps") var total_steps := 1_000_000
## How many times faster than real time the game runs while a behavior trains. Each physics tick stays the same length,
## so the game behaves the same. A scene in which nothing trains plays at normal speed.
@export_range(1, 100, 1) var time_scale := 1.0
## The number all randomness of the run comes from, RL.rng_for() too. -1 picks a new one for every run; set the seed a
## run showed on the Runs page to repeat it. A resumed run keeps the seed it started with.
@warning_ignore("shadowed_global_identifier")
@export var seed := AcademyContract.RANDOM_SEED
## The algorithm every training behavior uses, unless the behavior or the arena copies override it: an RLPpoConfig,
## RLA2cConfig or RLSacConfig.
@export_custom(PROPERTY_HINT_RESOURCE_TYPE, "RLAlgorithmConfig") var default_algorithm: Resource
## Where run folders are written.
@export_dir var runs_folder := "user://runs"
## Saves a checkpoint this often, so a run can go on after a crash. 0 saves one only when the run ends.
##
## A checkpoint is written after a policy update, so a long update can delay it.
@export_range(0.0, 120.0, 0.5, "or_greater", "suffix:min") var checkpoint_every := 10.0
## How many of the newest checkpoints a run keeps. Long-term ones do not count.
@export_range(1, 100, 1, "or_greater") var keep_checkpoints := 5
## Saves a checkpoint this often that is never deleted, so you can go back to an earlier point of the run. 0 saves none.
##
## Going on from one starts a new run. A replay buffer (SAC) is left out of it and fills up again.
@export_range(0.0, 1440.0, 1.0, "or_greater", "suffix:min") var long_term_every := 90.0
## How many recent episodes the mean reward is taken over: for RLStopAtReward, the best model and update_finished.
## There is no mean reward until that many episodes have ended.
@export_range(1, 10000, 1) var progress_episodes := 100
## Print one line in the Output panel or terminal for every policy update.
@export var print_progress := true
## Whether the game quits when training ends (see QuitWhen).
@export var quit_when_done := QuitWhen.HEADLESS

var _engine: Node


func _enter_tree() -> void:
	if _engine == null:
		_obey_launch()
		_engine = _find_or_make_engine()


## An Academy the game makes while it runs does what the launch says too: a launch that only plays trains nothing.
func _obey_launch() -> void:
	if has_meta(RLLaunchRequest.META):
		return
	var launch := RLGameLink.launch_of(self)
	if launch != null:
		launch.apply_to(self)
		quit_when_done = QuitWhen.NEVER


# docs: internal
## The C# engine node (AcademyRunner), or null without .NET.
func engine() -> Node:
	return _engine


# docs: internal
## The run so far (academy_status.gd): sessions, their progress, the problems found; null without .NET.
func status() -> RefCounted:
	return RLAcademyStatus.read(self)


# docs: internal
## Who plays `side` (RL.side_of) in the match that is on, as side_player_state.gd reads it; empty without .NET.
func player_of(side: Node) -> Dictionary:
	return _engine.call(AcademyContract.PLAYER_OF, side.get_instance_id()) if _engine != null else {}


## Ends training now. Each behavior writes its model and a checkpoint, so the run can be resumed.
func stop_training() -> void:
	if _engine != null:
		_engine.call(AcademyContract.STOP_TRAINING)


## Saves a checkpoint after each behavior's next policy update, to resume from if the game crashes later.
func request_checkpoint() -> void:
	if _engine != null:
		_engine.call(AcademyContract.REQUEST_CHECKPOINT)


## Changes time_scale. While a behavior trains, the game changes speed at once.
func set_time_scale(scale: float) -> void:
	time_scale = scale
	if _engine != null:
		_engine.call(AcademyContract.SET_TIME_SCALE, scale)


## The engine child (one added before the Academy entered the tree is kept), connected to this node's signals.
func _find_or_make_engine() -> Node:
	if not ClassDB.class_exists(&"CSharpScript"):
		if OS.has_feature("editor"):
			RLLog.error_once(NEEDS_DOTNET, "Training needs the .NET build of Godot; the agents play as their behaviors say.",
					str(get_path()))
		return null
	var runner: Node = null
	for child in get_children():
		var script: Script = child.get_script()
		if script != null and script.resource_path == AcademyContract.ENGINE_SCRIPT:
			runner = child
	var made := runner == null
	if made:
		runner = load(AcademyContract.ENGINE_SCRIPT).new()
		runner.name = &"AcademyRunner"
	runner.connect(AcademyContract.UPDATE_FINISHED, _on_update_finished)
	runner.connect(AcademyContract.TRAINING_FINISHED, _on_training_finished)
	runner.connect(AcademyContract.LESSON_CHANGED, _on_lesson_changed)
	if made:
		add_child(runner)
		move_child(runner, 0)
	return runner


func _on_update_finished(behavior: Resource, update: int, reward: float) -> void:
	update_finished.emit(behavior as RLBehavior, update, reward)


func _on_training_finished(behavior: Resource, run_folder: String) -> void:
	training_finished.emit(behavior as RLBehavior, run_folder)
	if _quits() and _engine.call(AcademyContract.IS_FINISHED):
		get_tree().quit()


func _on_lesson_changed(behavior: Resource, lesson: int) -> void:
	lesson_changed.emit(behavior as RLBehavior, lesson)


func _quits() -> bool:
	var main := get_tree().current_scene
	if main == null or not (main == self or main.is_ancestor_of(self)):
		return false
	match quit_when_done:
		QuitWhen.ALWAYS:
			return true
		QuitWhen.HEADLESS:
			return DisplayServer.get_name() == "headless"
	return false
