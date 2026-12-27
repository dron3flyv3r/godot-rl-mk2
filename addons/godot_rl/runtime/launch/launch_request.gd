@tool
class_name RLLaunchRequest
extends RefCounted
## Says what to do with a scene: train it, check it, play it or resume a run, with a few settings that replace the
## Academy's own. Hand it to RLLauncher.start(), or turn it into command-line arguments.
##
## A request travels to the new process as
## command-line arguments (to_args(), from_args()) and reaches the Academy as a meta entry (META, Keys) that carries
## the mode's id and what it does, so the Academy needs no list of modes. Overrides (time scale, total steps, runs
## folder, the Workers pick) replace the Academy's own only when set.

## Where the launcher leaves the request on the Academy.
const META := &"_rl_launch"
## The static method the learner (C#) calls to write a worker's command line: worker_args(scene, worker).
const WORKER_ARGS := &"worker_args"

const LaunchModes := preload("res://addons/godot_rl/runtime/launch/launch_modes.gd")


class RLKeys:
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
	const SIDE_PLAYERS := &"side_players"
	const MODEL := &"model"
	const OPTIONS := &"options"


class RLArgs:
	## Every key travels as --rl-<key with dashes>=<value>.
	const PREFIX := "--rl-"

	## A value as text without quotes or spaces, which Windows takes out of a command line.
	static func encode(value: Variant) -> String:
		return var_to_str(value).uri_encode()

	## The value of encode(), or of a Godot literal typed by hand.
	static func decode(text: String) -> Variant:
		var plain := text.uri_file_decode()
		var value: Variant = str_to_var(plain)
		return value if value != null else plain

	## decode() for a value that is text: without quotes it is plain text, also when it begins like a number.
	static func decode_text(text: String) -> String:
		var plain := text.uri_file_decode()
		var is_quoted := plain.length() >= 2 and plain.begins_with("\"") and plain.ends_with("\"")
		return str(str_to_var(plain)) if is_quoted else plain


## What the launch does with the scene: an RLTrainMode unless you set another. Setting it gives `options` the mode's own.
var mode: RLLaunchMode = RLTrainMode.new():
	set(value):
		mode = value
		options = value.new_options()
## The settings of the mode, of the class the mode names (RLLaunchMode.new_options()); null for a mode without any.
var options: RLLaunchOptions
## The scene to run (res:// path).
var scene := ""
## A run folder to continue from its newest checkpoint; empty: a new run.
var resume_from := ""
## The run's name in run.json; empty: the run folder's name.
var run_name := ""
## How many physics ticks a scene check runs.
var preflight_ticks := 200
## Replaces the Academy's Time Scale when not null.
var time_scale: Variant = null
## Replaces the Academy's Total Steps when not null.
var total_steps: Variant = null
## Replaces the Academy's Runs Folder when not empty.
var runs_folder := ""
# docs: internal
## Set when the process joins a learner: its worker arguments. Empty otherwise.
var worker := ""
## How many worker processes this launch uses, over the RLMultiProcess node's own layout: 0 for one process.
## null keeps the node's.
##
## The Train menu's Workers pick sets it; a number is that many worker processes.
var workers: Variant = null
## Measure the worker layout again before the run.
var recalibrate := false
## Who plays which side of a match (RLSidePlayer.side), when the launch does not train. Other sides play as their
## behaviors say.
var side_players: Array[RLSidePlayer] = []
## A model file that plays every agent it fits, whatever their behaviors say, when the launch does not train. Empty: the
## agents play as their behaviors say.
##
## The file may lie outside the project, such as a checkpoint in a run folder.
var model := ""


## A request that trains `scene_`.
static func train(scene_: String) -> RLLaunchRequest:
	var request := RLLaunchRequest.new()
	request.scene = scene_
	return request


## A request that checks `scene_` with `ticks` physics ticks of random actions and writes nothing.
static func preflight(scene_: String, ticks := 200) -> RLLaunchRequest:
	var request := train(scene_)
	request.mode = RLPreflightMode.new()
	request.preflight_ticks = ticks
	return request


## A request that runs `scene_` without training: the agents play their model or heuristic.
static func play(scene_: String) -> RLLaunchRequest:
	var request := train(scene_)
	request.mode = RLPlayMode.new()
	return request


## A request that continues a run from its newest checkpoint. `run_folder` is the timestamped folder under the runs
## folder, the one that holds a folder for each behavior. The folder of a long-term checkpoint
## (checkpoints/long_term/<seconds> in a run folder) starts a new run from it instead.
static func resume(scene_: String, run_folder: String) -> RLLaunchRequest:
	var request := train(scene_)
	request.resume_from = run_folder
	return request


## A request that plays `scene_` and records what its agents saw, did and earned, for the tools of the Tools page. Without
## `options_` it records with the defaults of RLRecordOptions.
static func record(scene_: String, options_ := RLRecordOptions.new()) -> RLLaunchRequest:
	var request := play(scene_)
	request.mode = RLRecordMode.new()
	request.options = options_
	return request


## A request that plays the matches of `scene_` at normal speed with `players` on the sides they name.
static func play_sides(scene_: String, players: Array[RLSidePlayer]) -> RLLaunchRequest:
	var request := play(scene_)
	request.side_players = players
	request.time_scale = 1.0
	return request


# docs: internal
## The request as the Academy reads it (Keys): the mode's id and what it does; the check's length only for a check;
## overrides only when set.
func to_dict() -> Dictionary:
	var data := {
		RLKeys.MODE: mode.id(),
		RLKeys.BUILDS_SESSIONS: mode.builds_sessions(),
		RLKeys.WRITES_RUN: mode.writes_run(),
		RLKeys.SCENE: scene,
		RLKeys.RESUME_FROM: resume_from,
		RLKeys.RUN_NAME: run_name,
	}
	if mode.is_check():
		data[RLKeys.PREFLIGHT_TICKS] = preflight_ticks
	if time_scale != null:
		data[RLKeys.TIME_SCALE] = float(time_scale)
	if total_steps != null:
		data[RLKeys.TOTAL_STEPS] = int(total_steps)
	if not runs_folder.is_empty():
		data[RLKeys.RUNS_FOLDER] = runs_folder
	if not worker.is_empty():
		data[RLKeys.WORKER] = worker
	if workers != null:
		data[RLKeys.WORKERS] = int(workers)
	if recalibrate:
		data[RLKeys.RECALIBRATE] = true
	if not model.is_empty():
		data[RLKeys.MODEL] = model
	if options != null:
		data[RLKeys.OPTIONS] = options.to_dict()
	if not side_players.is_empty():
		data[RLKeys.SIDE_PLAYERS] = side_players.map(func(player: RLSidePlayer) -> Dictionary: return player.to_dict())
	return data


# docs: internal
## The request `data` holds. Without a mode (no --rl-mode, or an empty one) it trains, quietly; a mode no launch mode
## answers is reported (launch.unknown_mode) and the request trains too.
static func from_dict(data: Dictionary) -> RLLaunchRequest:
	var request := RLLaunchRequest.new()
	var mode_id := StringName(data.get(RLKeys.MODE, &""))
	if not mode_id.is_empty():
		var mode_: RLLaunchMode = LaunchModes.create(mode_id)
		if mode_ != null:
			request.mode = mode_
	request.scene = String(data.get(RLKeys.SCENE, ""))
	request.resume_from = String(data.get(RLKeys.RESUME_FROM, ""))
	request.run_name = String(data.get(RLKeys.RUN_NAME, ""))
	request.preflight_ticks = int(data.get(RLKeys.PREFLIGHT_TICKS, request.preflight_ticks))
	if data.has(RLKeys.TIME_SCALE):
		request.time_scale = float(data[RLKeys.TIME_SCALE])
	if data.has(RLKeys.TOTAL_STEPS):
		request.total_steps = int(data[RLKeys.TOTAL_STEPS])
	request.runs_folder = String(data.get(RLKeys.RUNS_FOLDER, ""))
	request.worker = String(data.get(RLKeys.WORKER, ""))
	if data.has(RLKeys.WORKERS):
		request.workers = int(data[RLKeys.WORKERS])
	request.recalibrate = bool(data.get(RLKeys.RECALIBRATE, false))
	request.model = String(data.get(RLKeys.MODEL, ""))
	var given: Variant = data.get(RLKeys.OPTIONS)
	if request.options != null and given is Dictionary:
		request.options.from_dict(given)
	for player: Dictionary in data.get(RLKeys.SIDE_PLAYERS, []):
		request.side_players.append(RLSidePlayer.from_dict(player))
	return request


# docs: internal
## The command-line arguments of a worker the learner starts for `scene_` (an RLWorkerMode request carrying `worker_`,
## WorkerArgsCodec's text). The learner's launcher (C#, WorkerCommandLine) calls this, so one encoder writes every
## request's arguments and from_args() always reads what was written.
static func worker_args(scene_: String, worker_: String) -> PackedStringArray:
	var request := train(scene_)
	request.mode = RLWorkerMode.new()
	request.worker = worker_
	return request.to_args()


## The request as command-line arguments, for after the "--" of a Godot command line.
func to_args() -> PackedStringArray:
	var args := PackedStringArray()
	var data := to_dict()
	for key in data:
		args.append("%s%s=%s" % [RLArgs.PREFIX, String(key).replace("_", "-"), RLArgs.encode(data[key])])
	return args


## The request in `args`; null when they name no scene.
##
## A value typed by hand may be a Godot literal or plain text: --rl-scene=res://train.tscn.
static func from_args(args: PackedStringArray) -> RLLaunchRequest:
	var data := {}
	var keys := {}
	var key_names: Script = RLKeys
	for key in key_names.get_script_constant_map().values():
		keys[String(key).replace("_", "-")] = key
	var defaults := RLLaunchRequest.new()
	for arg in args:
		if not arg.begins_with(RLArgs.PREFIX) or not arg.contains("="):
			continue
		var name := arg.substr(RLArgs.PREFIX.length(), arg.find("=") - RLArgs.PREFIX.length())
		if keys.has(name):
			var key: StringName = keys[name]
			var text := arg.substr(arg.find("=") + 1)
			data[key] = RLArgs.decode_text(text) if defaults.get(key) is String else RLArgs.decode(text)
	if String(data.get(RLKeys.SCENE, "")).is_empty():
		return null
	return from_dict(data)


## The request this process was started with, or null.
static func from_command_line() -> RLLaunchRequest:
	return from_args(OS.get_cmdline_user_args())


# docs: internal
## Leaves the request where the Academy reads it; before the Academy enters the tree.
func apply_to(academy: Node) -> void:
	academy.set_meta(META, to_dict())
