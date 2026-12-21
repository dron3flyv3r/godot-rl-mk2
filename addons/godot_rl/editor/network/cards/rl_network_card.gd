@tool
@abstract
class_name RLNetworkCard
extends RLCard
## A card of the network view's side panel (the selected layer, the network; Analyze's weights later): the view makes
## every RLNetworkCard it finds (one new class_name file adds a card), frames each, orders them by order(), shows a card
## only while is_relevant() holds and hands it the selection whenever the network, the stream or the selected layer
## changes. The subject is a NetworkSelection.

const NetworkSelection := preload("res://addons/godot_rl/editor/network/network_selection.gd")


## False while the card has nothing to say about `selection`: its frame is hidden.
func is_relevant(_selection: NetworkSelection) -> bool:
	return true


@abstract func show(selection: NetworkSelection) -> void
