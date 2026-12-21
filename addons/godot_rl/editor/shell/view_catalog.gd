@tool
extends RefCounted
## Finds the views of one kind: one of each global class extending the kind's base (RLScreenPage, RLAgentDockSection,
## ...), available in this editor, by order() then title(). Read when a host is built, never per frame. Preloaded, no
## class_name.

const GlobalClasses := preload("res://addons/godot_rl/runtime/global_classes.gd")


## One of each view whose class extends `base` (an RLEditorView kind such as RLScreenPage).
static func create(base: Script, context: RLEditorContext) -> Array[RLEditorView]:
	var views: Array[RLEditorView] = []
	for script in GlobalClasses.extending(base.get_global_name()):
		var view: RLEditorView = script.new()
		if view.is_available(context):
			views.append(view)
	views.sort_custom(func(a: RLEditorView, b: RLEditorView) -> bool:
		return a.order() < b.order() or (a.order() == b.order() and a.title() < b.title()))
	return views
