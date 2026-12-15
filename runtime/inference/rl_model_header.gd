@tool
class_name RLModelHeader
extends Resource
## The parsed .rlmodel header: observations, action branches, graph, settings, metadata.

@export var version := 0
@export var observation_size := 0
@export var observation_names := PackedStringArray()
## [{"name", "kind", "head", "size", "low", "high", "labels"}]
@export var actions: Array[Dictionary] = []
## {"graph_version", "inputs", "nodes": [{"id", "op", "inputs", ...settings, "weights": {param: {"offset", "count"}}}], "outputs"}
@export var graph := {}
## [{"name", "default", "min", "max"}]
@export var settings: Array[Dictionary] = []
@export var weight_count := 0
@export var metadata := {}


## From the header JSON (Godot reads JSON numbers as floats; ints are converted here, once).
static func from_json(data: Dictionary, diagnostics: Array[RLDiagnostic] = []) -> RLModelHeader:
	push_error("RLModelHeader.from_json: not implemented")
	return null


## Godot's JSON parser returns every number as float.
static func int_of(value: Variant) -> int:
	return int(round(float(value)))
