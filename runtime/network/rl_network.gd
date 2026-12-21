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

const _NotBuilt := "Not built yet: part B (the GDScript network API)."

@export var sharing: Sharing = Sharing.SEPARATE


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


## The network contract (network_contract.gd TRACE): records this network for one stream.
func _rl_network_trace(_request: Dictionary) -> Dictionary:
	push_error(_NotBuilt)
	return {}
