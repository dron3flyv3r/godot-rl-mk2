@tool
class_name RLNetworkInspector
extends RLInspectorSection
## The network of an RLBehavior, after its properties (the Network field is the last): what the network is (its
## weights, inputs, memory) or why it cannot be built (the layer, its line and the code), checked from the observations
## the scene declares, so a problem shows before Train is pressed; Show network opens it whole.

const BehaviorNetworkCard := preload("res://addons/godot_rl/editor/inspectors/network/behavior_network_card.gd")
const NetworkPreviewSource := preload("res://addons/godot_rl/editor/network/previews/network_preview_source.gd")
const TracedNetworkPreviews := preload("res://addons/godot_rl/editor/network/previews/traced_network_previews.gd")

## Where the networks come from; tests set a source of their own.
var source: NetworkPreviewSource = TracedNetworkPreviews.new()


func title() -> String:
	return "Network"


func order() -> int:
	return 18


func handles(object: Object) -> bool:
	return object is RLBehavior


func parse_end(object: Object, sink: InspectorSink) -> void:
	sink.add_control(BehaviorNetworkCard.new(context, object as RLBehavior, source))
