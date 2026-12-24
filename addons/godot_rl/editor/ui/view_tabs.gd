@tool
extends RefCounted
## Shows one of a host's RLTabView views at a time (the screen's pages, a run's tabs, a model's tabs), picked with a
## selector the host placed (a TabBar or a SegmentedControl), each view's controls (its content, a page's toolbar) where
## the host placed them. The host adds every view with its controls, then hands the views its subject (set_subject: the
## chosen run, the chosen model): a view is in the selector only while it is_relevant() for it, and the view on screen
## is handed it (show()) when it changed; a view off screen is handed it when it comes on screen. The view the user
## picked is kept from subject to subject while it is relevant. While the host is active (set_active) the view on screen
## is told shown(), polled and told hidden() when it leaves. open() brings a view forward at a target (focus()).
## Preloaded, no class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")
const RLSegmentedControl := preload("res://addons/godot_rl/editor/ui/segmented_control.gd")

## The user picked another view.
signal picked(view: RLTabView)


## The control the user picks a view with, as ViewTabs needs it.
@abstract class RLSelector:
	@abstract func control() -> Control
	@abstract func add(title: String) -> void
	@abstract func set_icon(index: int, icon: Texture2D) -> void
	@abstract func set_hidden(index: int, hidden: bool) -> void
	@abstract func is_hidden(index: int) -> bool
	@abstract func title_of(index: int) -> String
	## Shows `index` as picked without telling ViewTabs.
	@abstract func select(index: int) -> void
	## Calls `picked` with the index the user picks.
	@abstract func on_pick(picked_: Callable) -> void


class RLTabBarSelector extends RLSelector:
	var tab_bar: TabBar
	var _syncing := false

	func _init(tab_bar_: TabBar) -> void:
		tab_bar = tab_bar_

	func control() -> Control:
		return tab_bar

	func add(title: String) -> void:
		_syncing = true
		tab_bar.add_tab(title)
		_syncing = false

	func set_icon(index: int, icon: Texture2D) -> void:
		tab_bar.set_tab_icon(index, icon)

	func set_hidden(index: int, hidden: bool) -> void:
		if tab_bar.is_tab_hidden(index) != hidden:
			_syncing = true
			tab_bar.set_tab_hidden(index, hidden)
			_syncing = false

	func is_hidden(index: int) -> bool:
		return tab_bar.is_tab_hidden(index)

	func title_of(index: int) -> String:
		return tab_bar.get_tab_title(index)

	func select(index: int) -> void:
		if tab_bar.current_tab != index:
			_syncing = true
			tab_bar.current_tab = index
			_syncing = false

	func on_pick(picked_: Callable) -> void:
		tab_bar.tab_changed.connect(func(index: int) -> void:
			if not _syncing:
				picked_.call(index))


class RLSegmentSelector extends RLSelector:
	var segments: RLSegmentedControl
	var _syncing := false

	func _init(segments_: RLSegmentedControl) -> void:
		segments = segments_

	func control() -> Control:
		return segments

	func add(title: String) -> void:
		_syncing = true
		segments.add_option(title)
		_syncing = false

	func set_icon(index: int, icon: Texture2D) -> void:
		segments.set_option_icon(index, icon)

	func set_hidden(index: int, hidden: bool) -> void:
		segments.set_option_hidden(index, hidden)

	func is_hidden(index: int) -> bool:
		return segments.is_option_hidden(index)

	func title_of(index: int) -> String:
		return segments.option_text(index)

	func select(index: int) -> void:
		_syncing = true
		segments.select(index)
		_syncing = false

	func on_pick(picked_: Callable) -> void:
		segments.selected_changed.connect(func(index: int) -> void:
			if not _syncing:
				picked_.call(index))


## Every view added, in the order added.
var views: Array[RLTabView] = []
## When true (a run's or a model's tabs) no view is listed without a subject; false (the screen's pages): every
## relevant view is, subject or not.
var needs_subject := true
## Whether the selector shows the views' icons.
var shows_icons := true

var _selector: RLSelector
var _parts: Array[Array] = []
## The view on screen (an index into views), -1 for none.
var _current := -1
## The view the user picked last; null until one was.
var _picked: RLTabView
## Per view: it has not been handed the subject as it is now.
var _stale: Array[bool] = []
var _subject: Variant = null
var _active := false


static func with_tab_bar(tab_bar: TabBar) -> RefCounted:
	tab_bar.clip_tabs = true
	return new(RLTabBarSelector.new(tab_bar))


static func with_segments(segments: RLSegmentedControl) -> RefCounted:
	return new(RLSegmentSelector.new(segments))


func _init(selector: RLSelector) -> void:
	_selector = selector
	_selector.on_pick(_on_picked)
	_selector.control().theme_changed.connect(_update_icons)


## Adds `view`, shown with `parts` (its content, a page's toolbar), which start hidden.
func add(view: RLTabView, parts: Array[Control]) -> void:
	views.append(view)
	_parts.append(parts)
	_stale.append(true)
	_selector.add(view.title())
	for part in parts:
		part.visible = false


## The views' subject is `subject` now (null: none), or it changed: the relevant views are listed, the one on screen
## is handed it.
func set_subject(subject: Variant) -> void:
	_subject = subject
	_stale.fill(true)
	var relevant := PackedInt32Array()
	for i in views.size():
		var is_relevant := _has_subject() and views[i].is_relevant(subject)
		_selector.set_hidden(i, not is_relevant)
		if is_relevant:
			relevant.append(i)
	_select(_to_show(relevant))


## Whether any view is listed now.
func has_listed() -> bool:
	return range(views.size()).any(func(i: int) -> bool: return not _selector.is_hidden(i))


## The host came on screen (true) or left it: the view on screen is told so.
func set_active(active: bool) -> void:
	if active == _active:
		return
	_active = active
	if _current < 0:
		return
	if active:
		views[_current].shown()
	else:
		views[_current].hidden()


func is_active() -> bool:
	return _active


## The host's poll: the view on screen reads what changed since.
func poll() -> void:
	if _active and _current >= 0:
		views[_current].poll()


## The view on screen; null for none.
func current() -> RLTabView:
	return views[_current] if _current >= 0 else null


## The view of script `script`, or null.
func of(script: Script) -> RLTabView:
	return views[index_of(script)] if index_of(script) >= 0 else null


func index_of(script: Script) -> int:
	for i in views.size():
		if views[i].get_script() == script:
			return i
	return -1


## The controls the view of script `script` was added with; empty for none.
func parts_of(script: Script) -> Array[Control]:
	var index := index_of(script)
	var parts: Array[Control] = _parts[index] if index >= 0 else []
	return parts


## Whether the view of script `script` is in the selector now.
func is_listed(script: Script) -> bool:
	var index := index_of(script)
	return index >= 0 and not _selector.is_hidden(index)


## The titles of the listed views, in order.
func listed_titles() -> PackedStringArray:
	var titles := PackedStringArray()
	for i in views.size():
		if not _selector.is_hidden(i):
			titles.append(_selector.title_of(i))
	return titles


## Shows the view of script `script` as the user's pick would; false when it is not listed.
func pick(script: Script) -> bool:
	if not is_listed(script):
		return false
	_on_picked(index_of(script))
	return true


## Shows the view of script `script` (null: the one on screen) and has it bring `target` forward (null: nothing).
func open(script: Script, target: Variant = null) -> void:
	if script != null and not pick(script):
		return
	if target != null and current() != null:
		current().focus(target)


func _has_subject() -> bool:
	return _subject != null or not needs_subject


## The view the user picked when it is relevant, else the first relevant one; -1 when none is.
func _to_show(relevant: PackedInt32Array) -> int:
	var picked_ := views.find(_picked)
	if picked_ >= 0 and relevant.has(picked_):
		return picked_
	return relevant[0] if not relevant.is_empty() else -1


func _select(index: int) -> void:
	if index != _current:
		if _current >= 0:
			_set_parts_visible(_current, false)
			if _active:
				views[_current].hidden()
		_current = index
		if index >= 0:
			_set_parts_visible(index, true)
			_hand(index)
			if _active:
				views[index].shown()
	if index >= 0:
		_selector.select(index)
		_hand(index)


func _set_parts_visible(index: int, visible: bool) -> void:
	for part: Control in _parts[index]:
		part.visible = visible


func _hand(index: int) -> void:
	if _stale[index] and _has_subject():
		_stale[index] = false
		views[index].show(_subject)


func _on_picked(index: int) -> void:
	if index < 0 or index >= views.size():
		return
	_picked = views[index]
	_select(index)
	picked.emit(_picked)


func _update_icons() -> void:
	if not shows_icons:
		return
	var control := _selector.control()
	for i in views.size():
		_selector.set_icon(i, RLTheme.icon_or_null(control, views[i].icon_name()))
