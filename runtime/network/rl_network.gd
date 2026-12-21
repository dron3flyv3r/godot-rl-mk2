@tool
@abstract
class_name RLNetwork
extends Resource
## A network written in GDScript, set on a behavior's Network field. Make the layers in _build(), wire them in
## forward(). forward() runs once, before training, on recording tensors: what it records is the network. Its
## @export fields are its settings in the Inspector.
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

## Mirrors GodotRL.NN.Graphs.Sharing: which heads share a body. Apart means apart weights.
enum Sharing { SHARED, SEPARATE, PER_HEAD }

const Recorder := preload("res://addons/godot_rl/runtime/network/trace/trace_recorder.gd")
const ModuleTree := preload("res://addons/godot_rl/runtime/network/trace/module_tree.gd")
const ErrorCatcher := preload("res://addons/godot_rl/runtime/network/trace/trace_error_catcher.gd")
const TraceSource := preload("res://addons/godot_rl/runtime/network/trace/trace_source.gd")
const RunnableScripts := preload("res://addons/godot_rl/runtime/io/runnable_scripts.gd")

@export var sharing: Sharing = Sharing.SEPARATE:
	set(value):
		sharing = value
		emit_changed()

## Set while a trace runs: the network is the root of its module paths ("").
var _rl_path := ""
var _rl_recorder: Recorder
var _rl_inputs: RLInputs


## Makes the network's layers. Called once per trace, after the Inspector's values are set.
func _build() -> void:
	pass


## The body: features the plugin puts the algorithm's heads on.
@abstract func forward(inputs: RLInputs) -> RLTensor


## Every head itself, replacing forward() and the plugin's heads. Return null (the default) to use forward().
func _heads(_inputs: RLInputs) -> RLHeadMap:
	return null


## Old paths of renamed fields, so models trained before the rename still load.
func _renames() -> Array[RLRename]:
	return []


## The inputs of the stream being traced, for a _build() that sizes its layer lists by them (one encoder per tensor
## observation); null outside a trace.
func traced_inputs() -> RLInputs:
	return _rl_inputs


## The network contract (network_contract.gd TRACE): records this network for one stream. Builds the modules afresh,
## gives each its path, runs _heads() or else forward() on recording values, and returns the recorded nodes.
func _rl_network_trace(request: Dictionary) -> Dictionary:
	var recorder := Recorder.new(request)
	recorder.script_path = RunnableScripts.script_path(get_script())
	if not TraceSource.tracks_calls():
		recorder.fail(Recorder.NO_CALL_STACK, "", "This build tracks no script call stacks, which naming the network's ops needs.")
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
