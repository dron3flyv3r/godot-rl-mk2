@tool
extends RefCounted
## Keeps the pictures of camera sensors away from VisibleOnScreenNotifier2D and 3D nodes: "on screen" goes on meaning what the
## player sees. Preloaded, no class_name.
##
## The engine tells a notifier that it came on screen when a draw sees it, and that it left when a draw does not see it,
## whoever draws. So during a sensor's draw nobody can see the ones off screen, and the ones on screen are seen in a shelter,
## wherever they or the game's cameras are by now. The next frame then finds every notifier as the last one left it.
##
## A 2D notifier takes what is drawn below it along to the shelter, so it cannot be there while the pictures are drawn. The
## engine forgets it meanwhile, and a second draw, of the shelter alone, makes it known as on screen again.

const DrawnNodes := preload("res://addons/godot_rl/runtime/sensors/drawn_nodes.gd")
const NotifierMemory3D := preload("res://addons/godot_rl/runtime/sensors/notifier_memory_3d.gd")
const RLShelter2D := preload("res://addons/godot_rl/runtime/sensors/notifier_shelter_2d.gd")
const RLShelter3D := preload("res://addons/godot_rl/runtime/sensors/notifier_shelter_3d.gd")

static var _shelter_2d: RLShelter2D
static var _shelter_3d: RLShelter3D


## Draws what is queued without any notifier noticing.
static func draw_past(tree: SceneTree) -> void:
	var flat := tree.get_nodes_in_group(DrawnNodes.NOTIFIERS_2D)
	var deep := tree.get_nodes_in_group(DrawnNodes.NOTIFIERS_3D)
	var flat_on_screen := flat.filter(func(notifier: VisibleOnScreenNotifier2D) -> bool: return notifier.is_on_screen())
	var deep_on_screen := deep.filter(NotifierMemory3D.holds_on_screen)
	var deep_away := NotifierMemory3D.away()
	deep_on_screen.append_array(deep_away)
	flat.map(RLShelter2D.hide_away)
	deep.map(RLShelter3D.hide_away)
	if not deep_on_screen.is_empty():
		if _shelter_3d == null:
			_shelter_3d = RLShelter3D.new()
		deep_on_screen.map(_shelter_3d.take_in)
		_shelter_3d.be_seen()
	RenderingServer.force_draw(false)
	if not flat_on_screen.is_empty():
		_make_known(flat_on_screen, not deep_on_screen.is_empty())
	flat.filter(_is_still_there).map(RLShelter2D.listen)
	deep.filter(_is_still_there).map(RLShelter3D.bring_back)
	deep_away.filter(is_instance_valid).map(RLShelter3D.send_away)


static func _make_known(on_screen: Array[Node], with_3d: bool) -> void:
	if _shelter_2d == null:
		_shelter_2d = RLShelter2D.new()
	on_screen.filter(_is_still_there).map(_shelter_2d.take_in)
	_shelter_2d.be_seen()
	if with_3d:
		_shelter_3d.be_seen()
	RenderingServer.force_draw(false)
	on_screen.filter(_is_still_there).map(RLShelter2D.bring_back)


## A game that waits for the end of a draw may take nodes away then.
static func _is_still_there(notifier: Variant) -> bool:
	return is_instance_valid(notifier) and notifier.is_inside_tree()
