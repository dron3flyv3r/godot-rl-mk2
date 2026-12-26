@tool
extends RefCounted
## Which VisibleOnScreenNotifier3D nodes the engine holds for on screen. One that is taken out of the tree and put back before
## the next frame says it is off screen, but the engine still has it on screen, and tells it so only when it leaves.
## Preloaded, no class_name.

## The instance id of a notifier that left the tree while on screen -> the frames drawn by then.
static var _left_at: Dictionary[int, int] = {}


## Call it whenever the notifier enters the tree.
static func follow(notifier: VisibleOnScreenNotifier3D) -> void:
	if not _left_in_this_frame(notifier.get_instance_id()):
		_forget(notifier)
	_listen(notifier.tree_exiting, _remember, notifier)
	_listen(notifier.screen_exited, _forget, notifier)


static func holds_on_screen(notifier: VisibleOnScreenNotifier3D) -> bool:
	return notifier.is_on_screen() or _left_at.has(notifier.get_instance_id())


## Those that are out of the tree now, and that the next frame must find on screen if they are back by then.
static func away() -> Array[Node]:
	var notifiers: Array[Node] = []
	for id: int in _left_at.keys():
		var notifier := instance_from_id(id) as VisibleOnScreenNotifier3D
		if notifier != null and notifier.is_inside_tree():
			continue
		if notifier != null and _left_in_this_frame(id):
			notifiers.append(notifier)
		else:
			_left_at.erase(id)
	return notifiers


static func _left_in_this_frame(id: int) -> bool:
	return _left_at.get(id, -1) == Engine.get_frames_drawn()


static func _remember(notifier: VisibleOnScreenNotifier3D) -> void:
	if holds_on_screen(notifier):
		_left_at[notifier.get_instance_id()] = Engine.get_frames_drawn()


static func _forget(notifier: VisibleOnScreenNotifier3D) -> void:
	_left_at.erase(notifier.get_instance_id())


## A copy of a node may have the connections of the original.
static func _listen(told: Signal, handler: Callable, notifier: VisibleOnScreenNotifier3D) -> void:
	if told.is_connected(handler):
		told.disconnect(handler)
	told.connect(handler.bind(notifier))
