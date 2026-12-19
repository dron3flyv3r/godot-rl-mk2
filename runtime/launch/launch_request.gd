@tool
class_name RLLaunchRequest
extends RefCounted
## What to do with a scene in a process of its own: its mode (an RLLaunchMode: train it, check it with a few physics
## ticks of random actions, play it, or a project's own mode) and the scene. A request travels to the new process as
## command-line arguments (to_args(), from_args()) and reaches the Academy as a meta entry (META, Keys) that carries
## the mode's id and what it does, so the Academy needs no list of modes. Overrides (time scale, total steps, runs
## folder, the Workers pick) replace the Academy's own only when set.

## Where the launcher leaves the request on the Academy.
const META := &"_rl_launch"
## The static method the learner (C#) calls to write a worker's command line: worker_args(scene, worker).
const WORKER_ARGS := &"worker_args"

const LaunchModes := preload("res://addons/godot_rl/runtime/launch/launch_modes.gd")


class Keys:
	const MODE := &"mode"
	const BUILDS_SESSIONS := &"builds_sessions"
	const WRITES_RUN := &"writes_run"
	const SCENE := &"scene"
	const RESUME_FROM := &"resume_from"
	const RUN_NAME := &"run_name"
	const PREFLIGHT_TICKS := &"preflight_ticks"
	const TIME_SCALE := &"time_scale"
	const TOTAL_STEPS := &"total_steps"
	const RUNS_FOLDER := &"runs_folder"
	const WORKER := &"worker"
	const WORKERS := &"workers"
	const RECALIBRATE := &"recalibrate"


class Args:
	## Every key travels as --rl-<key with dashes>=<value>.
	const PREFIX := "--rl-"


var mode: RLLaunchMode = RLTrainMode.new()
## The scene to run (res:// path).
var scene := ""
## A run folder to continue from its newest checkpoint; empty: a new run.
var resume_from := ""
## The run's name in run.json; empty: the run folder's name.
var run_name := ""
var preflight_ticks := 200
## Replaces the Academy's time scale when not null.
var time_scale: Variant = null
## Replaces the Academy's total steps when not null.
var total_steps: Variant = null
## Replaces the Academy's runs folder when not empty.
var runs_folder := ""
## Set when the process joins a learner: its worker arguments (WorkerArgsCodec's text). Empty otherwise.
var worker := ""
## The Train menu's Workers pick for this launch, over the RLMultiProcess node's own layout: 0 for one process, a number
## for that many worker processes; null keeps the node's.
var workers: Variant = null
## Measure the layout again before the run (the Train menu's "Recalibrate before the next run").
var recalibrate := false


static func train(scene_: String) -> RLLaunchRequest:
	var request := RLLaunchRequest.new()
	request.scene = scene_
	return request


static func preflight(scene_: String, ticks := 200) -> RLLaunchRequest:
	var request := train(scene_)
	request.mode = RLPreflightMode.new()
	request.preflight_ticks = ticks
	return request


static func play(scene_: String) -> RLLaunchRequest:
	var request := train(scene_)
	request.mode = RLPlayMode.new()
	return request


## Continues a run (a timestamped folder under the runs folder) from its newest checkpoint.
static func resume(scene_: String, run_folder: String) -> RLLaunchRequest:
	var request := train(scene_)
	request.resume_from = run_folder
	return request


## The request as the Academy reads it (Keys): the mode's id and what it does; the check's length only for a check;
## overrides only when set.
func to_dict() -> Dictionary:
	var data := {
		Keys.MODE: mode.id(),
		Keys.BUILDS_SESSIONS: mode.builds_sessions(),
		Keys.WRITES_RUN: mode.writes_run(),
		Keys.SCENE: scene,
		Keys.RESUME_FROM: resume_from,
		Keys.RUN_NAME: run_name,
	}
	if mode.is_check():
		data[Keys.PREFLIGHT_TICKS] = preflight_ticks
	if time_scale != null:
		data[Keys.TIME_SCALE] = float(time_scale)
	if total_steps != null:
		data[Keys.TOTAL_STEPS] = int(total_steps)
	if not runs_folder.is_empty():
		data[Keys.RUNS_FOLDER] = runs_folder
	if not worker.is_empty():
		data[Keys.WORKER] = worker
	if workers != null:
		data[Keys.WORKERS] = int(workers)
	if recalibrate:
		data[Keys.RECALIBRATE] = true
	return data


## The request `data` holds. Without a mode (no --rl-mode, or an empty one) it trains, quietly; a mode no launch mode
## answers is reported (launch.unknown_mode) and the request trains too.
static func from_dict(data: Dictionary) -> RLLaunchRequest:
	var request := RLLaunchRequest.new()
	var mode_id := StringName(data.get(Keys.MODE, &""))
	if not mode_id.is_empty():
		var mode_: RLLaunchMode = LaunchModes.create(mode_id)
		if mode_ != null:
			request.mode = mode_
	request.scene = String(data.get(Keys.SCENE, ""))
	request.resume_from = String(data.get(Keys.RESUME_FROM, ""))
	request.run_name = String(data.get(Keys.RUN_NAME, ""))
	request.preflight_ticks = int(data.get(Keys.PREFLIGHT_TICKS, request.preflight_ticks))
	if data.has(Keys.TIME_SCALE):
		request.time_scale = float(data[Keys.TIME_SCALE])
	if data.has(Keys.TOTAL_STEPS):
		request.total_steps = int(data[Keys.TOTAL_STEPS])
	request.runs_folder = String(data.get(Keys.RUNS_FOLDER, ""))
	request.worker = String(data.get(Keys.WORKER, ""))
	if data.has(Keys.WORKERS):
		request.workers = int(data[Keys.WORKERS])
	request.recalibrate = bool(data.get(Keys.RECALIBRATE, false))
	return request


## The command-line arguments of a worker the learner starts for `scene_` (an RLWorkerMode request carrying `worker_`,
## WorkerArgsCodec's text). The learner's launcher (C#, WorkerCommandLine) calls this, so one encoder writes every
## request's arguments and from_args() always reads what was written.
static func worker_args(scene_: String, worker_: String) -> PackedStringArray:
	var request := train(scene_)
	request.mode = RLWorkerMode.new()
	request.worker = worker_
	return request.to_args()


## Command-line arguments for the user part of a Godot command line (after "--").
func to_args() -> PackedStringArray:
	var args := PackedStringArray()
	var data := to_dict()
	for key in data:
		args.append("%s%s=%s" % [Args.PREFIX, String(key).replace("_", "-"), var_to_str(data[key])])
	return args


## The request in `args`; null when they hold none (no scene).
static func from_args(args: PackedStringArray) -> RLLaunchRequest:
	var data := {}
	var keys := {}
	var key_names: Script = Keys
	for key in key_names.get_script_constant_map().values():
		keys[String(key).replace("_", "-")] = key
	for arg in args:
		if not arg.begins_with(Args.PREFIX) or not arg.contains("="):
			continue
		var name := arg.substr(Args.PREFIX.length(), arg.find("=") - Args.PREFIX.length())
		if keys.has(name):
			data[keys[name]] = str_to_var(arg.substr(arg.find("=") + 1))
	if String(data.get(Keys.SCENE, "")).is_empty():
		return null
	return from_dict(data)


## The request this process was started with, or null.
static func from_command_line() -> RLLaunchRequest:
	return from_args(OS.get_cmdline_user_args())


## Leaves the request where the Academy reads it; before the Academy enters the tree.
func apply_to(academy: Node) -> void:
	academy.set_meta(META, to_dict())
