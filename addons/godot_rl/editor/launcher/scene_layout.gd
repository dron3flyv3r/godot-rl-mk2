@tool
extends RefCounted
## What the editor can tell about the layout the next run of a scene uses: the numbers its RLMultiProcess node holds by
## hand, the update budget its training behaviors calibrate under (asked of the C# side, LayoutBudgetInspection, which
## computes it as a run does), and the layout this machine measured for them (LayoutCache). The Inspector's Layout block,
## the Train menu and the Workers tab read it here, so they agree. Preloaded, no class_name.

const RLLayoutCache := preload("res://addons/godot_rl/editor/launcher/layout_cache.gd")
const MultiProcessNode := preload("res://addons/godot_rl/editor/launcher/multi_process_node.gd")
const RLSceneCensus := preload("res://addons/godot_rl/editor/inspectors/support/scene_census.gd")
const ConfigChecks := preload("res://addons/godot_rl/editor/inspectors/support/config_checks.gd")


## How the C# side is reached. Mirrors GodotRL.LayoutBudgetInspection.Bridge.
class RLBridge:
	const SCRIPT := "res://addons/godot_rl/training/Inspector/LayoutBudgetInspection.cs"
	const METHOD := "Budget"


static var _inspection: Object


## The layout measured for `scene` with `node`'s numbers held and under its scene's budget, or null. Without a node (a
## saved scene that is not open) it is the entry of a node on Auto, its budget not compared.
static func measured(scene: String, node: Object) -> RLLayoutCache.RLEntry:
	return RLLayoutCache.find(scene, MultiProcessNode.fixed_workers(node), MultiProcessNode.fixed_copies(node), budget_of(node))


## The update budget of the scene `node` is in, as far as the editor can tell; null without a node in a scene or without
## .NET.
static func budget_of(node: Object) -> RLLayoutCache.RLBudget:
	if not node is Node or not ConfigChecks.available():
		return null
	var academy := (node as Node).get_parent() as RLAcademy
	var root: Node = (node as Node).owner if (node as Node).owner != null else node
	if academy == null:
		return null
	var configs: Array[Resource] = []
	for use in RLSceneCensus.of(root).uses:
		if use.behavior == null or use.behavior.mode != RLBehavior.BehaviorMode.TRAIN:
			continue
		var config: Resource = use.behavior.algorithm_or(academy.default_algorithm)
		if config != null:
			configs.append(ConfigChecks.live_copy(config))
	var allow_larger := bool(node.get(MultiProcessNode.RLProperties.ALLOW_LARGER_UPDATES))
	return RLLayoutCache.RLBudget.of(_bridge().call(RLBridge.METHOD, configs, allow_larger))


static func _bridge() -> Object:
	if _inspection == null:
		_inspection = load(RLBridge.SCRIPT).new()
	return _inspection
