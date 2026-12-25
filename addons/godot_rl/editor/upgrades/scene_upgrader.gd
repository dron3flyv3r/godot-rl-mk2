@tool
extends RefCounted
## Brings each scene the editor opens up to date with this version of GodotRL (every RLSceneUpgrade), marks it unsaved and
## says so in the Output panel. A scene is looked at once per opening. Preloaded, no class_name.

const GlobalClasses := preload("res://addons/godot_rl/runtime/global_classes.gd")

var _port: RLEditorPort
var _upgrades: Array[RLSceneUpgrade] = []
## The instance ids of the scene roots looked at.
var _seen: Dictionary[int, bool] = {}


func _init(port: RLEditorPort) -> void:
	_port = port
	for script in GlobalClasses.of_kind(RLSceneUpgrade):
		_upgrades.append(script.new())
	_port.edited_scene_changed.connect(upgrade_edited_scene)
	# The plugin may be enabled with a scene open.
	upgrade_edited_scene.call_deferred()


func upgrade_edited_scene() -> void:
	var root := _port.edited_scene_root()
	if root == null or root.scene_file_path.is_empty() or _seen.has(root.get_instance_id()):
		return
	_seen[root.get_instance_id()] = true
	var titles := _upgrade(root)
	if not titles.is_empty():
		_port.mark_scene_unsaved()
		print("GodotRL: brought %s up to date: %s. Save the scene to keep it." % [root.scene_file_path, "; ".join(titles)])


## Upgrades every node the scene's file stores something for; the titles of the upgrades that changed something.
func _upgrade(root: Node) -> PackedStringArray:
	var titles := PackedStringArray()
	var file := ResourceLoader.load(root.scene_file_path, "PackedScene", ResourceLoader.CACHE_MODE_IGNORE) as PackedScene
	if file == null:
		return titles
	var state := file.get_state()
	for i in state.get_node_count():
		var node := root.get_node_or_null(state.get_node_path(i))
		if node == null:
			continue
		var stored := _stored(state, i)
		for upgrade in _upgrades:
			if upgrade.upgrade(node, stored) and not titles.has(upgrade.title()):
				titles.append(upgrade.title())
	return titles


static func _stored(state: SceneState, node: int) -> Dictionary[StringName, Variant]:
	var stored: Dictionary[StringName, Variant] = {}
	for i in state.get_node_property_count(node):
		stored[state.get_node_property_name(node, i)] = state.get_node_property_value(node, i)
	return stored
