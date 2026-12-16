@tool
extends RefCounted
## What the core says about the configs and the curriculum the Inspector shows: the kind's label ("PPO") and the problems a
## run would start with. The check runs in C# (training/Inspector), reached by script path so the plugin's editor code loads
## in an editor without .NET too, where there is nothing to say. Preloaded, no class_name.

const CONFIG_INSPECTION := "res://addons/godot_rl/training/Inspector/ConfigInspection.cs"
const LABEL := &"label"
const PROBLEMS := &"problems"
const CHECK_CONFIG := &"Inspect"

static var _config_check: Object


## False in an editor without .NET.
static func available() -> bool:
	return ClassDB.class_exists(&"CSharpScript")


## The kind's label of an algorithm or optimizer config ("PPO", "Adam"); empty when there is none to say.
static func label_of(config: Resource) -> String:
	return String(_inspect(config).get(LABEL, ""))


## The problems the core finds in the config's values: the ones a run would stop on, and the warnings.
static func problems_of(config: Resource) -> Array[RLDiagnostic]:
	return _diagnostics(_inspect(config).get(PROBLEMS, []))


static func _inspect(config: Resource) -> Dictionary:
	if not available() or config == null:
		return {}
	if _config_check == null:
		_config_check = load(CONFIG_INSPECTION).new()
	return _config_check.call(CHECK_CONFIG, _live_copy(config))


## The editor loads a scene's non-@tool C# resources as placeholders, which the core cannot read; a fresh instance of the same
## script with the same values (nested resources too) can be.
static func _live_copy(config: Resource) -> Resource:
	var script: Script = config.get_script()
	if script == null:
		return config
	var copy: Resource = script.new()
	for property in config.get_property_list():
		if property["usage"] & PROPERTY_USAGE_STORAGE == 0 or property["name"] == &"script":
			continue
		var value: Variant = config.get(property["name"])
		copy.set(property["name"], _live_copy(value) if value is Resource and value.get_script() != null else value)
	return copy


## The diagnostics a C# check returned in the RLDiagnostic.from_dict form.
static func diagnostics_of(entries: Array) -> Array[RLDiagnostic]:
	return _diagnostics(entries)


static func _diagnostics(entries: Array) -> Array[RLDiagnostic]:
	var found: Array[RLDiagnostic] = []
	for entry in entries:
		found.append(RLDiagnostic.from_dict(entry))
	return found
