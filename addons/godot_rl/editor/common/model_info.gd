@tool
extends RefCounted
## What the editor shows about a model file: where it came from (the origin a training run writes into every model,
## OriginKeys; a model of an unnamed run in its run folder is known by the folder), which runtimes have checked it (C#: the run verified the file before writing it; GDScript: checked
## here by building the GDScript policy and running it once), what it expects (observation size and names, action
## branches), how it was trained to be played (its decision period), its network (layers and weight count) and all of
## its metadata (what uses it: ProjectDependencies, ModelUsers). read() returns null with problems for a file that cannot be read. Preloaded, no class_name.

const RLRunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")
const RLModelLayer := preload("res://addons/godot_rl/editor/common/model_layer.gd")


class RLOriginKeys:
	const RUN := "origin_run"
	const BEHAVIOR := "origin_behavior"
	const SCENE := "origin_scene"
	const STEPS := "origin_steps"
	const REWARD := "origin_reward"
	const RATING := "origin_rating"
	const VERIFIED_BY := "verified_by"
	const C_SHARP_RUNTIME := "csharp"



var path := ""
var model: RLModel
var origin_run := ""
var origin_behavior := ""
var origin_scene := ""
var origin_steps: Variant = null
var origin_reward: Variant = null
## How strong it was in self-play when it was saved; null without self-play.
var origin_rating: Variant = null
var csharp_verified := false
var gdscript_verified := false
## Why the GDScript runtime cannot run it; empty when it can.
var gdscript_problems: Array[RLDiagnostic] = []
## Physics ticks between two decisions the model was trained at; null when the model does not say.
var decision_period: Variant = null
## Whether the agents repeated their action between decisions, and decisions per second ("15 decisions/s"); null when
## the model does not say.
var repeat_actions: Variant = null
var decisions_per_second: Variant = null
## The model decided when the game asked, not at a rate.
var on_request := false
var observation_size := 0
var observation_names := PackedStringArray()
var actions: Array[RLActionBranch] = []
var layers: Array[RLModelLayer] = []
var weight_count := 0
var metadata := {}


static func read(model_path: String, problems: Array[RLDiagnostic] = []) -> RefCounted:
	var model_ := RLModel.load_file(model_path, problems)
	if model_ == null:
		return null
	var info: RefCounted = load("res://addons/godot_rl/editor/common/model_info.gd").new()
	info.path = model_path
	info._describe(model_)
	return info


func _describe(model_: RLModel) -> void:
	model = model_
	var header := model.header
	metadata = header.metadata
	origin_run = String(metadata.get(RLOriginKeys.RUN, _run_folder_name()))
	origin_behavior = String(metadata.get(RLOriginKeys.BEHAVIOR, ""))
	origin_scene = String(metadata.get(RLOriginKeys.SCENE, ""))
	if metadata.has(RLOriginKeys.STEPS):
		origin_steps = int(metadata[RLOriginKeys.STEPS])
	if metadata.has(RLOriginKeys.REWARD):
		origin_reward = float(metadata[RLOriginKeys.REWARD])
	if metadata.has(RLOriginKeys.RATING):
		origin_rating = float(metadata[RLOriginKeys.RATING])
	csharp_verified = metadata.get(RLOriginKeys.VERIFIED_BY, "") == RLOriginKeys.C_SHARP_RUNTIME
	if header.training != null:
		decision_period = header.training.decision_period
		repeat_actions = header.training.repeat_actions
		decisions_per_second = header.training.decisions_per_second()
		on_request = header.training.on_request
	observation_size = header.observation_size
	observation_names = header.observation_names
	actions = header.branches()
	weight_count = header.weight_count
	for node in header.graph.get("nodes", []):
		layers.append(RLModelLayer.of(node))
	gdscript_verified = _runs_in_gdscript()


## A run without a name is known by its folder: the run folder holding this model's behavior folder, when it is one.
func _run_folder_name() -> String:
	var behavior_folder := path.get_base_dir()
	if not FileAccess.file_exists(behavior_folder.path_join(RLRunFolder.RUN_JSON)):
		return ""
	return behavior_folder.get_base_dir().get_file()


## Builds the GDScript policy and runs it on one row of zeros.
func _runs_in_gdscript() -> bool:
	var policy := RLPolicy.from_model(model, gdscript_problems)
	if policy == null:
		return false
	var row := PackedFloat32Array()
	row.resize(observation_size)
	var mask := PackedByteArray()
	var acted := policy.act(row, mask, 1, true, 1.0, RandomNumberGenerator.new())
	return not acted.is_empty() and gdscript_problems.is_empty()
