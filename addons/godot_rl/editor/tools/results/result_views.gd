@tool
extends RefCounted
## Turns a result tree (what a tool shows, as C#'s ResultTree writes it) into controls. The view of a kind is the script
## views/<kind>_view.gd, so a new kind is a new file. Preloaded, no class_name.

const ResultTree := preload("res://addons/godot_rl/editor/tools/results/result_tree.gd")
const RLResultSource := preload("res://addons/godot_rl/editor/tools/results/result_source.gd")
const RLResultView := preload("res://addons/godot_rl/editor/tools/results/result_view.gd")
const UnknownResult := preload("res://addons/godot_rl/editor/tools/results/unknown_result.gd")
const RLChartSync := preload("res://addons/godot_rl/editor/runs/charts/chart_sync.gd")

const VIEW_PATH := "res://addons/godot_rl/editor/tools/results/views/%s_view.gd"


## The control for `tree`. `handle` is the OpenToolHandle a click goes to (null: none); `of_action` when the tree is the
## result of an action. The control does not keep the handle alive.
static func build(tree: Dictionary, handle: RefCounted, of_action: bool) -> Control:
	return build_from(tree, RLResultSource.new(handle, of_action))


## Shows a newer `tree` in a control build() made. False when its kind is another: build a new control then. The same
## Dictionary again changes nothing.
static func update(control: Control, tree: Dictionary) -> bool:
	var view := control as RLResultView
	if view == null or view.kind != kind_of(tree):
		return false
	view.show_result(tree)
	return true


## The line charts in `control` share the axis, smoothing and zoom of `sync` from now on, also those a later tree adds.
static func follow(control: Control, sync: RLChartSync) -> void:
	var view := control as RLResultView
	if view != null:
		view.source.sync = sync
		view.follow(sync)


## The view for one place in a tree whose other views share `source`.
static func build_from(tree: Dictionary, source: RLResultSource) -> RLResultView:
	var kind := kind_of(tree)
	var path := VIEW_PATH % kind
	var view: RLResultView = load(path).new() if kind.is_valid_identifier() and ResourceLoader.exists(path) else UnknownResult.new()
	view.kind = kind
	view.source = source
	view.show_result(tree)
	if source.sync != null:
		view.follow(source.sync)
	return view


## Makes the views in `parent` show `trees`, one each and in order: a view whose kind stayed is kept.
static func show_in(parent: Container, trees: Array, source: RLResultSource) -> void:
	for i in trees.size():
		var current: Control = parent.get_child(i) if i < parent.get_child_count() else null
		if current != null and update(current, trees[i]):
			continue
		if current != null:
			parent.remove_child(current)
			current.free()
		var view := build_from(trees[i], source)
		parent.add_child(view)
		parent.move_child(view, i)
	while parent.get_child_count() > trees.size():
		parent.get_child(parent.get_child_count() - 1).free()


## The views in `parent`, in order.
static func views_in(parent: Container) -> Array[RLResultView]:
	var views: Array[RLResultView] = []
	views.assign(parent.get_children())
	return views


static func kind_of(tree: Dictionary) -> String:
	return tree.get(ResultTree.RLKeys.KIND, "")
