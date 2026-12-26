@tool
extends RefCounted
## The one way from the editor's views to the tools in C#. It makes the bridge the first time a view needs it, keeps it in the tree
## under `home`, and says when a build is about to unload C# (unloading) and when the new code is in (loaded). What it hands out from
## C# (an open tool's handle) must not be kept after unloading. Preloaded, no class_name.

const RLToolBridgeSource := preload("res://addons/godot_rl/editor/tools/tool_bridge_source.gd")
const RLToolbox := preload("res://addons/godot_rl/editor/tools/toolbox.gd")
const Keys := preload("res://addons/godot_rl/editor/tools/tool_bridge_keys.gd")

## C# is about to be unloaded: let go of every handle and free what was drawn with it, now.
signal unloading()
## The new code is in.
signal loaded()

enum RLState {
	READY,
	## This editor has no .NET.
	NO_DOTNET,
	## The C# project was never built.
	NOT_BUILT,
	## A build is being loaded.
	RELOADING,
	## A build should have been loaded long ago.
	STUCK,
}

const EXPLANATIONS := {
	RLState.READY: "",
	RLState.NO_DOTNET: "The tools are written in C#. Open this project in the .NET version of Godot to use them.",
	RLState.NOT_BUILT: "The C# project is not built yet. Press Build at the top right of the editor; the tools then show up here.",
	RLState.RELOADING: "",
	RLState.STUCK: "The new build was not loaded, because some C# code holds on to the old one: a handler on a static event, a thread or a timer that was never stopped. Restart the editor to load it.",
}
const STUBBORN := "%s did not stop for the build. The tools come back when it has ended; if they do not, build again."
## A build is loaded in a second or two; after this long something keeps it from being loaded.
const STUCK_AFTER_MSEC := 10_000

var _home: Node
var _source: RLToolBridgeSource
var _bridge: Node
var _is_reloading := false
## When the last unload began.
var _unloaded_at := 0


func _init(home: Node, source: RLToolBridgeSource = null) -> void:
	_home = home
	_source = source if source != null else RLToolBridgeSource.new()


func state() -> RLState:
	if _is_reloading:
		return RLState.STUCK if Time.get_ticks_msec() - _unloaded_at > STUCK_AFTER_MSEC else RLState.RELOADING
	if is_instance_valid(_bridge):
		return RLState.READY
	if not _source.has_dotnet():
		return RLState.NO_DOTNET
	return RLState.READY if _source.is_built() else RLState.NOT_BUILT


func is_ready() -> bool:
	return state() == RLState.READY


## What the user should know about the tools as a whole; empty when all is well.
func notice() -> String:
	var blocking := stubborn()
	return STUBBORN % ", ".join(blocking) if not blocking.is_empty() else String(EXPLANATIONS[state()])


## The tools a build waits for because they do not stop, by name. Read from the bridge node's metadata: there is no C# to ask meanwhile.
func stubborn() -> PackedStringArray:
	return _bridge.get_meta(Keys.RLToolbox.STUBBORN, PackedStringArray()) if _is_reloading and is_instance_valid(_bridge) else PackedStringArray()


## The tools there are for `subject` (ToolSubject); empty while the tools are not ready.
func toolbox(subject: Dictionary) -> RLToolbox:
	var answer: Variant = _connected_bridge().call(&"Toolbox", subject) if is_ready() else null
	return RLToolbox.of(answer if answer is Dictionary else {})


## Opens a tool: its GodotRL.Tools.OpenToolHandle, or null when there is no such tool or the tools are not ready.
func open(tool_id: String, subject: Dictionary, saved: Dictionary) -> RefCounted:
	return _connected_bridge().call(&"Open", tool_id, subject, saved) if is_ready() else null


func _connected_bridge() -> Node:
	if not is_instance_valid(_bridge):
		_bridge = _source.make()
		_bridge.connect(&"Unloading", _on_unloading)
		_bridge.connect(&"Loaded", _on_loaded)
		_home.add_child(_bridge)
	return _bridge


func _on_unloading() -> void:
	_is_reloading = true
	_unloaded_at = Time.get_ticks_msec()
	unloading.emit()


func _on_loaded() -> void:
	_is_reloading = false
	loaded.emit()
