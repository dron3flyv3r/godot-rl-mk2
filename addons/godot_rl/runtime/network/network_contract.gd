extends RefCounted
## What the session and a GDScript network (RLNetwork) say to each other: the session reads SHARING, then calls TRACE
## once per stream with a request and reads the answer (Keys).
## runtime_cs/Bridge/RLContract.Network.cs holds the same names. Preloaded, no class_name.

const SCRIPT := "res://addons/godot_rl/runtime/network/network_contract.gd"
## The GDScript base every network script extends (RLNetwork), whose HEADS is the default.
const BASE := "res://addons/godot_rl/runtime/network/rl_network.gd"

## Called with a request (the stream, its inputs with their shapes, whether it reads the action): builds the network
## (_build()), runs forward() or _heads() on recording tensors and returns what it recorded, or an error.
const TRACE := &"_rl_network_trace"
## The method a network overrides to define every head itself; then it is traced once, as the shared stream.
const HEADS := &"_heads"
## The network's property holding its RLNetwork.RLSharing (which heads share a body).
const SHARING := &"sharing"


## The trace's request and answer, as Dictionaries:
##   request {stream, has_action, inputs: [{id, shape}]}
##   answer  {inputs_read, nodes, features, heads, renames: [{from, to}], expected_inputs: {node id: shape}}, or
##           {error: {code, path, message, file, line}}
## Each node is canonical graph node JSON with its "info", as NetworkGraph writes it. features is null when heads (a
## {head name: node id} Dictionary) is given, and the other way round. expected_inputs holds the input shape each layer
## made with one (RLLayer.expected_input) expects, which C# checks once it knows the shapes (layer.bad_input).
class RLKeys:
	const STREAM := "stream"
	const HAS_ACTION := "has_action"
	const INPUTS := "inputs"
	const ID := "id"
	const SHAPE := "shape"
	const INPUTS_READ := "inputs_read"
	const NODES := "nodes"
	const FEATURES := "features"
	const HEADS := "heads"
	const RENAMES := "renames"
	const FROM := "from"
	const TO := "to"
	const ERROR := "error"
	const CODE := "code"
	const PATH := "path"
	const MESSAGE := "message"
	const FILE := "file"
	const LINE := "line"
	const EXPECTED_INPUTS := "expected_inputs"
