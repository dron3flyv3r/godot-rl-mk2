@tool
class_name RLNetworkInspector
extends RLInspectorSection
## The network of an RLBehavior, right under its Network field: what the network is (its weights, inputs, memory) or why
## it cannot be built (the layer, its line and the code), traced from what the scene's agents declare, so a problem
## shows before Train is pressed; Show network opens it whole.

const BehaviorNetworkCard := preload("res://addons/godot_rl/editor/inspectors/network/behavior_network_card.gd")
const NetworkPreviewSource := preload("res://addons/godot_rl/editor/network/previews/network_preview_source.gd")
const Contract := preload("res://addons/godot_rl/runtime/rl_contract.gd")
const TracedNetworkPreviews := preload("res://addons/godot_rl/editor/network/previews/traced_network_previews.gd")

## Where the networks come from; tests set a source of their own.
var source: NetworkPreviewSource = TracedNetworkPreviews.new()


func title() -> String:
	return "Network"


func order() -> int:
	return 18


func handles(object: Object) -> bool:
	return object is RLBehavior


func parse_property(object: Object, property: StringName, sink: InspectorSink) -> bool:
	if property == Contract.Behavior.NETWORK:
		sink.add_control_below(property, BehaviorNetworkCard.new(context, object as RLBehavior, source))
	return false
