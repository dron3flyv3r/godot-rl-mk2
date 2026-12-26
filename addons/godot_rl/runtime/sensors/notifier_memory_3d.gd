@tool
extends RefCounted
## Which VisibleOnScreenNotifier3D nodes the engine holds for on screen. One that is taken out of the tree and put back before
## the next draw says it is off screen, but the engine still has it on screen, and tells it so only when it leaves.
## Preloaded, no class_name.

const LEFT_TREE_AT := &"_rl_left_tree_at"

static var _sensor_draws := 0


## Call it whenever the notifier enters the tree.
static func follow(notifier: VisibleOnScreenNotifier3D) -> void:
	if notifier.get_meta(LEFT_TREE_AT, 0) != _draws():
		_forget(notifier)
	if not notifier.screen_exited.is_connected(_forget):
		notifier.tree_exiting.connect(_remember.bind(notifier))
		notifier.screen_exited.connect(_forget.bind(notifier))


static func holds_on_screen(notifier: VisibleOnScreenNotifier3D) -> bool:
	return notifier.is_on_screen() or notifier.has_meta(LEFT_TREE_AT)


## Sensors drew: the engine has now forgotten the notifiers that were out of the tree.
static func sensors_drew() -> void:
	_sensor_draws += 1


static func _remember(notifier: VisibleOnScreenNotifier3D) -> void:
	if holds_on_screen(notifier):
		notifier.set_meta(LEFT_TREE_AT, _draws())


static func _forget(notifier: VisibleOnScreenNotifier3D) -> void:
	notifier.remove_meta(LEFT_TREE_AT)


static func _draws() -> int:
	return Engine.get_frames_drawn() + _sensor_draws
