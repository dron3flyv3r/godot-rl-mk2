@tool
extends RefCounted
## What the core's analysis says about a graph: each node's layer name, output shape, parameter count and state size,
## and the network hash. Asked of the C# side (NetworkInspection) by script path, so the plugin's editor code loads in
## an editor without .NET too, where it answers nothing. Preloaded, no class_name.

const CoreJson := preload("res://addons/godot_rl/runtime/inference/core_json.gd")

## How the C# side is reached. Mirrors GodotRL.NetworkInspection.Bridge.
class RLBridge:
	const SCRIPT := "res://addons/godot_rl/training/Inspector/NetworkInspection.cs"
	const METHOD := "Analyze"
	const TRACE := "Trace"


## The answer's keys. Mirrors GodotRL.NetworkInspection.Keys.
class RLKeys:
	const NODES := "nodes"
	const LAYER := "layer"
	const SUMMARY := "summary"
	const SHAPE := "shape"
	const PARAMETERS := "parameters"
	const WEIGHTS := "weights"
	const STATE := "state"
	const HASH := "hash"
	const PROBLEMS := "problems"
	const VARIABLE_DIM := -1


static var _inspection: Object


## False in an editor without .NET, before the first C# build (or in a game that ships without the plugin's training code).
static func available() -> bool:
	return ClassDB.class_exists(&"CSharpScript") and ResourceLoader.exists(RLBridge.SCRIPT) and (load(RLBridge.SCRIPT) as Script).can_instantiate()


## The C# side, made once; null without .NET.
static func instance() -> Object:
	if not available():
		return null
	if _inspection == null:
		_inspection = load(RLBridge.SCRIPT).new()
	return _inspection


## {nodes: {id: {layer, summary, shape, parameters, weights, state}}, hash, problems} for the canonical graph `graph`
## (weights: each trainable parameter's shape by its name); empty without .NET.
static func analyze(graph: Dictionary) -> Dictionary:
	var inspection := instance()
	if inspection == null:
		return {}
	return inspection.call(RLBridge.METHOD, CoreJson.text_of(graph))
