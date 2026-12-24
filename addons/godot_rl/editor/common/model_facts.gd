@tool
extends RefCounted
## What a model file is as a file: its format version, its size on disk and what one decision costs in GDScript (the
## average time of a few decisions of its policy on zeros, measured here, so it is a guide and not a benchmark; null
## when the policy cannot run in GDScript). Preloaded, no class_name.

const RLModelInfo := preload("res://addons/godot_rl/editor/common/model_info.gd")

## The measuring stops after this many decisions, or after the time budget, whichever is first.
const MAX_DECISIONS := 50
const TIME_BUDGET_USEC := 20000

var format_version := 0
var size_bytes := 0
## Milliseconds per decision in GDScript; null when it cannot be measured.
var decision_milliseconds: Variant = null


static func of(info: RLModelInfo) -> RefCounted:
	var facts: RefCounted = load("res://addons/godot_rl/editor/common/model_facts.gd").new()
	facts.format_version = info.model.header.version
	facts.size_bytes = _file_size(info.path)
	facts.decision_milliseconds = _measure(info) if info.gdscript_verified else null
	return facts


## "rlmodel v5 · 18 KB".
func format_label() -> String:
	return "rlmodel v%d · %s" % [format_version, size_label(size_bytes)]


## "0.03 ms in GDScript", or "not measured".
func decision_label() -> String:
	if decision_milliseconds == null:
		return "not measured"
	return "%s ms in GDScript" % String.num(float(decision_milliseconds), 2 if float(decision_milliseconds) >= 0.01 else 3)


static func size_label(bytes: int) -> String:
	if bytes < 1024:
		return "%d B" % bytes
	if bytes < 1024 * 1024:
		return "%d KB" % roundi(bytes / 1024.0)
	return "%.1f MB" % (bytes / 1048576.0)


static func _file_size(path: String) -> int:
	var file := FileAccess.open(path, FileAccess.READ)
	return file.get_length() if file != null else 0


static func _measure(info: RLModelInfo) -> Variant:
	var problems: Array[RLDiagnostic] = []
	var policy := RLPolicy.from_model(info.model, problems)
	if policy == null:
		return null
	var row := PackedFloat32Array()
	row.resize(info.observation_size)
	var mask := PackedByteArray()
	var random := RandomNumberGenerator.new()
	policy.act(row, mask, 1, true, 1.0, random)
	var start := Time.get_ticks_usec()
	var decisions := 0
	while decisions < MAX_DECISIONS and Time.get_ticks_usec() - start < TIME_BUDGET_USEC:
		policy.act(row, mask, 1, true, 1.0, random)
		decisions += 1
	return (Time.get_ticks_usec() - start) / 1000.0 / maxi(decisions, 1)
