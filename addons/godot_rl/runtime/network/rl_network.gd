@tool
@abstract
class_name RLNetwork
extends Resource
## A network you write in GDScript and put on a behavior's Network field: make the layers in _build() and
## connect them in forward(). Its @export fields are its settings in the Inspector.
##
## forward() runs once, before training, on recording tensors: what it records is the network.
##
##     class_name ShooterNetwork
##     extends RLNetwork
##
##     @export var hidden := 128
##     var torso: RLMlp
##
##     func _build() -> void:
##         torso = RLMlp.new([hidden, hidden])
##
##     func forward(obs: RLInputs) -> RLTensor:
##         return torso.forward(obs.vector())

## Whether the actor (picks the actions) and the critic (judges them, only while training) have their own layers:
## SHARED is one set for both, SEPARATE one set each, PER_HEAD one for the actor and one for each critic output.
##
## Mirrors GodotRL.NN.Graphs.Sharing.
enum RLSharing { SHARED, SEPARATE, PER_HEAD }

const RLRecorder := preload("res://addons/godot_rl/runtime/network/trace/trace_recorder.gd")
const ModuleTree := preload("res://addons/godot_rl/runtime/network/trace/module_tree.gd")
const ErrorCatcher := preload("res://addons/godot_rl/runtime/network/trace/trace_error_catcher.gd")
const TraceSource := preload("res://addons/godot_rl/runtime/network/trace/trace_source.gd")
const RunnableScripts := preload("res://addons/godot_rl/runtime/io/runnable_scripts.gd")

## Whether the actor and the critic have their own layers. A network with _heads() ignores it.
@export var sharing: RLSharing = RLSharing.SEPARATE:
	set(value):
		sharing = value
		emit_changed()

## Set while a trace runs: the network is the root of its module paths ("").
var _rl_path := ""
var _rl_recorder: RLRecorder
var _rl_inputs: RLInputs


## Make the layers here and keep each one in a variable. Its name becomes the name of its weights in the model.
##
## Called once per trace, after the Inspector's values are set.
func _build() -> void:
	pass


## Connect the layers here and return what the last one gives. GodotRL adds the actor's and the critic's last
## layers. Look at no values here: it runs once, before training.
@abstract func forward(inputs: RLInputs) -> RLTensor


## Override to make the last layers yourself: return every head the algorithm needs, and forward() is then only
## what you call from here. Return null (the default) to let GodotRL add them.
func _heads(_inputs: RLInputs) -> RLHeadMap:
	return null


## Return one RLRename for each layer variable you renamed, so a stopped run still resumes.
func _renames() -> Array[RLRename]:
	return []


## What the network reads, for a _build() that needs it, such as one encoder for each image.
##
## The inputs of the stream being traced; null outside a trace.
func traced_inputs() -> RLInputs:
	return _rl_inputs


## The network contract (network_contract.gd TRACE): records this network for one stream. Builds the modules afresh,
## gives each its path, runs _heads() or else forward() on recording values, and returns the recorded nodes.
func _rl_network_trace(request: Dictionary) -> Dictionary:
	var recorder := RLRecorder.new(request)
	recorder.script_path = RunnableScripts.script_path(get_script())
	if not TraceSource.tracks_calls():
		recorder.fail(RLRecorder.NO_CALL_STACK, "", "This build tracks no script call stacks, which naming the network's ops needs.")
		return recorder.answer(null, null, [], {})
	var catcher := ErrorCatcher.new()
	OS.add_logger(catcher)
	_rl_recorder = recorder
	_rl_inputs = RLInputs._of(recorder)
	ModuleTree.clear(self)
	_build()
	ModuleTree.adopt_children(self, _rl_path, {}, recorder)
	var heads := _heads(_rl_inputs)
	var features: RLTensor = forward(_rl_inputs) if heads == null else null
	var answer := recorder.answer(features, heads, _renames(), catcher.first())
	OS.remove_logger(catcher)
	recorder.close()
	_rl_inputs = null
	return answer
