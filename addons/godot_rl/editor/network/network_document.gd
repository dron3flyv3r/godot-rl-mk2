@tool
extends RefCounted
## A network as the network view shows it, from a stored graph (a model file) or a traced one (the behavior being
## edited): its inputs and layer nodes in graph order, the streams they belong to, which node gives each head, and what
## is known about the network script (its name and file, renames, hash). problem says why a trace failed; a document
## with a problem may have no nodes. NetworkReader makes one. Preloaded, no class_name.

const RLNetworkNode := preload("res://addons/godot_rl/editor/network/network_node.gd")
const RLNetworkProblem := preload("res://addons/godot_rl/editor/network/network_problem.gd")
const RLNetworkRename := preload("res://addons/godot_rl/editor/network/network_rename.gd")

## The core's Sharing (the graph's "sharing", in snake case), and UNKNOWN for a graph that does not say.
enum RLSharing {
	## One stream gives every head (also a script's own heads).
	SHARED,
	## The actor and the critic each have their own trace of forward(), with their own weights.
	SEPARATE,
	## The actor and one stream per critic head.
	PER_HEAD,
	UNKNOWN,
}

const SHARED_STREAM := "shared"
## The head the actions come from.
const POLICY_HEAD := "policy"

## The network script's name ("ShooterNetwork"); empty when unknown.
var title := ""
## The script that defines it; empty when unknown.
var script_path := ""
## The behavior it was trained or traced for; empty when unknown.
var behavior := ""
## What the source says about the network in words ("PPO's default network: MLP 64, 64"); may be empty.
var description := ""
## Inputs first, then layer nodes in graph order.
var nodes: Array[RLNetworkNode] = []
## Head name -> the id of the node that gives it.
var outputs := {}
## The streams in the order their first node comes.
var streams := PackedStringArray()
var network_hash := ""
## How the network's streams share weights. A model file holds the actor's stream only, so this is what the network
## was traced with, not what the streams here show.
var sharing := RLSharing.UNKNOWN
var renames: Array[RLNetworkRename] = []
## Weights the model file holds; -1 when the network was not saved (then it is the sum of the nodes' parameters).
var weight_count := -1
## The action branches, in order, where known: they name what the policy head gives ("gaussian 2").
var branches: Array[RLActionBranch] = []
## What the reader should be wary of in what is shown (heads taken from another scene); empty when nothing.
var warning := ""
## Why the network could not be traced or sized; null when it could.
var problem: RLNetworkProblem

var _by_id := {}
var _stream_nodes := {}


## Adds `added` after the ones added before; the stream list follows.
func add(added: RLNetworkNode) -> void:
	added.index = nodes.size()
	nodes.append(added)
	_by_id[added.id] = added
	_stream_nodes.clear()
	if not added.stream.is_empty() and not streams.has(added.stream):
		streams.append(added.stream)


func node(id: String) -> RLNetworkNode:
	return _by_id.get(id)


func has_nodes() -> bool:
	return not nodes.is_empty()


func inputs() -> Array[RLNetworkNode]:
	return nodes.filter(func(n: RLNetworkNode) -> bool: return n.is_input())


## The Sharing a graph's "sharing" names (the core's value in snake case); UNKNOWN for any other.
static func sharing_named(name: String) -> RLSharing:
	return RLSharing.get(name.to_upper(), RLSharing.UNKNOWN)


## What one stream draws: its own nodes and what they read (inputs, preprocessing); every node for "" or a network of
## one stream.
func nodes_in(stream: String) -> Array[RLNetworkNode]:
	if stream.is_empty() or streams.size() <= 1:
		return nodes
	if not _stream_nodes.has(stream):
		_stream_nodes[stream] = _reached_from(stream)
	return _stream_nodes[stream]


## Every weight of the network.
func weights() -> int:
	if weight_count >= 0:
		return weight_count
	var total := 0
	for n in nodes:
		total += maxi(n.parameters, 0)
	return total


## The weights of the nodes of one stream (not what streams share, such as the preprocessing).
func weights_in(stream: String) -> int:
	var total := 0
	for n in nodes:
		if n.stream == stream:
			total += maxi(n.parameters, 0)
	return total


## Values of state an agent keeps between decisions: the memory of the stream that gives the policy (a critic's memory
## of its own is kept only while it trains); of every stream when no node gives a policy.
func state_size() -> int:
	var policy := node(outputs.get(POLICY_HEAD, ""))
	var total := 0
	for n in nodes:
		if policy == null or policy.stream.is_empty() or n.stream == policy.stream:
			total += n.state_size
	return total


## The node whose module path is `path` in `stream` (any stream for ""), or null.
func node_at(path: String, stream := "") -> RLNetworkNode:
	for n in nodes:
		if n.path == path and (stream.is_empty() or n.stream == stream or n.stream.is_empty()):
			return n
	return null


## The ids of the nodes that read `id`'s output.
func readers_of(id: String) -> PackedStringArray:
	var readers := PackedStringArray()
	for n in nodes:
		if n.inputs.has(id):
			readers.append(n.id)
	return readers


## Whether the core's analysis sized the nodes (false without .NET or for a graph it rejected).
func has_shapes() -> bool:
	return nodes.any(func(n: RLNetworkNode) -> bool: return not n.is_input() and n.has_shape())


func _reached_from(stream: String) -> Array[RLNetworkNode]:
	var reached := {}
	var pending: Array[String] = []
	for n in nodes:
		if n.stream == stream:
			pending.append(n.id)
	while not pending.is_empty():
		var id: String = pending.pop_back()
		if reached.has(id) or not _by_id.has(id):
			continue
		reached[id] = true
		pending.append_array(Array((_by_id[id] as RLNetworkNode).inputs))
	return nodes.filter(func(n: RLNetworkNode) -> bool: return reached.has(n.id))
