@tool
@abstract
extends RefCounted
## Where the Inspector's network card gets the network of the behavior being edited, before any run: its Network field
## (empty: the algorithm's default network) traced with the observations the scene's agents declare. The editor uses
## TracedNetworkPreviews; tests give a source of their own. Preloaded, no class_name.

const RLNetworkDocument := preload("res://addons/godot_rl/editor/network/network_document.gd")


## The traced network, or a document whose problem says why the trace failed; null when the network cannot be traced in
## this editor at all.
@abstract func preview(behavior: RLBehavior, context: RLEditorContext) -> RLNetworkDocument
