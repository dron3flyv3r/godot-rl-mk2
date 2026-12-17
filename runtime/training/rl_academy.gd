class_name RLAcademy
extends Node
## Trains the behaviors of the agents in its scene: one training session per behavior, until total_steps
## (or stop_at_reward, or stop_training()). Each session writes its run to runs_folder; when it ends, its
## agents play the model it wrote. Children that are RLAcademyModule nodes add to training (a curriculum).
## Training runs in C#: the Academy makes the engine (AcademyRunner.cs) its first child when it enters
## the tree. Without .NET it reports academy.needs_dotnet once and does nothing; the agents play as
## their behaviors say.

const AcademyContract := preload("res://addons/godot_rl/runtime/training/academy_contract.gd")
const AcademyStatus := preload("res://addons/godot_rl/runtime/training/academy_status.gd")
## Error: The scene has an RLAcademy, but this Godot build has no .NET, so nothing trains; the agents play as their
## behaviors say.
## Fix: Train in the .NET build of Godot with the C# project built (the Build button). A game that only plays a model
## needs no Academy.
const NEEDS_DOTNET := &"academy.needs_dotnet"

## When the game quits after every session ended. HEADLESS and ALWAYS quit only when the Academy is part
## of the main scene (not when a test or tool adds it).
enum QuitWhen { NEVER, HEADLESS, ALWAYS }

## A session finished update `update`; `reward` is the mean reward of its recent episodes.
signal update_finished(behavior: RLBehavior, update: int, reward: float)
## A session ended; its run (model.rlmodel, checkpoints, metrics) is in `run_folder`.
signal training_finished(behavior: RLBehavior, run_folder: String)
## A curriculum moved a behavior to lesson `lesson`.
signal lesson_changed(behavior: RLBehavior, lesson: int)

## Steps each behavior trains for.
@export_range(1, 1_000_000_000, 1, "or_greater", "suffix:steps") var total_steps := 1_000_000
## Physics runs this many times faster while training (same step length).
@export_range(1, 100, 1) var time_scale := 1.0
## The run's root seed: sessions, curricula and RL.rng_for() streams derive from it. -1 picks a new seed for every run;
## any other number gives the same run each time. The Runs page shows the seed a run used: set it here to repeat that run.
## A resumed run keeps the seed it started with.
@export var seed := AcademyContract.RANDOM_SEED
## The algorithm config (an RLAlgorithmConfig resource, C#) of every TRAIN behavior that does not override it with its
## own (RLBehavior.override_algorithm).
@export_custom(PROPERTY_HINT_RESOURCE_TYPE, "RLAlgorithmConfig") var default_algorithm: Resource
@export_dir var runs_folder := "user://runs"
## Stop a behavior's training once its recent episodes average stop_at_reward.
@export var stop_at_reward_enabled := false
@export var stop_at_reward := 0.0
## How many recent episodes the progress reward (stop_at_reward, best model, update_finished) averages.
@export_range(1, 10000, 1) var progress_episodes := 100
## Log one line per update.
@export var print_progress := true
@export var quit_when_done := QuitWhen.HEADLESS

var _engine: Node


func _enter_tree() -> void:
	if _engine == null:
		_engine = _find_or_make_engine()


## The C# engine node (AcademyRunner), or null without .NET.
func engine() -> Node:
	return _engine


## The run so far (academy_status.gd): sessions, their progress, the problems found; null without .NET.
func status() -> RefCounted:
	return AcademyStatus.read(self)


## Ends every session now (StoppedByUser): each writes its model and a checkpoint.
func stop_training() -> void:
	if _engine != null:
		_engine.call(AcademyContract.STOP_TRAINING)


## Every running session writes a checkpoint after its next update.
func request_checkpoint() -> void:
	if _engine != null:
		_engine.call(AcademyContract.REQUEST_CHECKPOINT)


func set_time_scale(scale: float) -> void:
	time_scale = scale
	if _engine != null:
		_engine.call(AcademyContract.SET_TIME_SCALE, scale)


## The engine child (one added before the Academy entered the tree is kept), connected to this node's signals.
func _find_or_make_engine() -> Node:
	if not ClassDB.class_exists(&"CSharpScript"):
		RLLog.error_once(NEEDS_DOTNET, "Training needs the .NET build of Godot; the agents play as their behaviors say.",
				str(get_path()))
		return null
	var engine: Node = null
	for child in get_children():
		var script: Script = child.get_script()
		if script != null and script.resource_path == AcademyContract.ENGINE_SCRIPT:
			engine = child
	var made := engine == null
	if made:
		engine = load(AcademyContract.ENGINE_SCRIPT).new()
		engine.name = &"AcademyRunner"
	engine.connect(AcademyContract.UPDATE_FINISHED, _on_update_finished)
	engine.connect(AcademyContract.TRAINING_FINISHED, _on_training_finished)
	engine.connect(AcademyContract.LESSON_CHANGED, _on_lesson_changed)
	if made:
		add_child(engine)
		move_child(engine, 0)
	return engine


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
