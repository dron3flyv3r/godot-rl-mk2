@tool
extends RefCounted
## Finds the Train menu entry that is the launcher's default (the one the run bar's Train button and the Live page's Train
## button run), among the entries any script of the project adds. Preloaded, no class_name.

const ViewCatalog := preload("res://addons/godot_rl/editor/shell/view_catalog.gd")


## The first entry (by group, then order) that says it is the default; null when this editor has none.
static func default_of(context: RLEditorContext) -> RLLauncherEntry:
	var found: Array[RLEditorView] = ViewCatalog.create(RLLauncherEntry, context)
	found.sort_custom(func(a: RLLauncherEntry, b: RLLauncherEntry) -> bool:
		return a.group() < b.group() or (a.group() == b.group() and a.order() < b.order()))
	for entry: RLLauncherEntry in found:
		if entry.is_default():
			return entry
	return null
