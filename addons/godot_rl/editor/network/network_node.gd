@tool
extends RefCounted
## One box of a network as the network view shows it: a graph input (an observation the network reads) or a layer node,
## with where it sits in the network script (its module path, stream and source line), whether the plugin added it,
## and what the core's analysis found (output shape, parameters, state); an input also says where its keys were declared.
## Preloaded, no class_name.

enum Part {
	## An observation the network reads.
	INPUT,
	## A layer the network script made.
	BODY,
	## A head the plugin added for the algorithm (policy, value).
	HEAD,
	## Input preprocessing the plugin added (normalising, clamping).
	PREPROCESSING,
}

## Layer ops that keep state between decisions.
const MEMORY_OPS: Array[String] = ["lstm", "gru"]
## The settings that hold a layer's size, the first found names it ("linear 128", "conv2d 16").
const SIZE_SETTINGS: Array[String] = ["units", "filters", "size"]
## The setting naming the function of a map or binary node ("relu", "add").
const FUNCTION_SETTING := "fn"
const ACTIVATION_SETTING := "activation"
const PATH_SEPARATOR := "."

const RLObservationSource := preload("res://addons/godot_rl/runtime/io/observation_source.gd")

var id := ""
## Its place in the document's graph order.
var index := 0
## The layer id ("linear", "conv2d"); empty for an input.
var op := ""
## The layer's name as the core calls it ("Linear", "Conv2D"); empty until analyzed.
var layer := ""
## The core's one-line summary of the settings ("128 units, ReLU"); empty until analyzed.
var summary := ""
## The node's settings as the graph stores them (units, activation, ...).
var settings := {}
## The ids of the inputs and nodes it reads, in order.
var inputs := PackedStringArray()
## Where it sits in the network script: "torso.layers.0"; an input's is its id.
var path := ""
## The stream it belongs to ("actor", "critic", "shared"); empty for what every stream reads (inputs, preprocessing).
var stream := ""
var part := Part.BODY
## The script and line that made it; empty when the graph does not say.
var source_file := ""
var source_line := 0
## Parameter name -> how many values it holds, where the model file says ({"weight": 896, "bias": 64}).
var weights := {}
## Parameter name -> its shape, in the layer's order, where the core's analysis found it ({"weight": [7212, 128]}).
var weight_shapes := {}
## The output shape of one row; empty while unknown.
var shape := PackedInt32Array()
## Trained values in the node; -1 while unknown.
var parameters := -1
## Values of state it keeps between decisions (memory); 0 for none.
var state_size := 0
## The observation key an input reads.
var input_name := ""
## Where an input's keys were declared (ObservationSource: an agent script's variable, a sensor), when a trace says.
var sources: Array[RLObservationSource] = []


func is_input() -> bool:
	return part == Part.INPUT


## Added by the plugin, not written in the network script (a head, preprocessing).
func is_added() -> bool:
	return part == Part.HEAD or part == Part.PREPROCESSING


func is_memory() -> bool:
	return state_size > 0 or MEMORY_OPS.has(op)


func has_source() -> bool:
	return not source_file.is_empty()


func has_shape() -> bool:
	return not shape.is_empty()


## The last part of its path: "0" for "torso.layers.0".
func short_name() -> String:
	return path.get_slice(PATH_SEPARATOR, path.get_slice_count(PATH_SEPARATOR) - 1)


## The modules it sits in, outermost first: ["torso", "torso.layers"] for "torso.layers.0".
func module_paths() -> PackedStringArray:
	var paths := PackedStringArray()
	var parts := path.split(PATH_SEPARATOR)
	for i in range(1, parts.size()):
		paths.append(PATH_SEPARATOR.join(parts.slice(0, i)))
	return paths


## What the node is, short: "linear 128", "conv2d 16", "relu", "concat"; an input's id.
func title() -> String:
	if is_input():
		return id
	if settings.has(FUNCTION_SETTING):
		return String(settings[FUNCTION_SETTING])
	for key in SIZE_SETTINGS:
		if settings.has(key):
			return "%s %d" % [op, int(settings[key])]
	return op


## The activation a layer applies after itself ("relu"); empty for none.
func activation() -> String:
	return String(settings.get(ACTIVATION_SETTING, ""))
