@tool
extends RefCounted
## The Train menu's entries, as any script of the project adds them: all of them by group then order, and the one that is
## the launcher's default (the entry the run bar's Train button and the empty Runs page's Train button run). Preloaded, no
## class_name.

const ViewCatalog := preload("res://addons/godot_rl/editor/shell/view_catalog.gd")


## Every entry found, by group, then order.
static func all(context: RLEditorContext) -> Array[RLLauncherEntry]:
	var entries: Array[RLLauncherEntry] = []
	for view in ViewCatalog.create(RLLauncherEntry, context):
		entries.append(view)
	entries.sort_custom(func(a: RLLauncherEntry, b: RLLauncherEntry) -> bool:
		return a.group() < b.group() or (a.group() == b.group() and a.order() < b.order()))
	return entries


## The first of `entries` that says it is the default; null when none does.
static func default_among(entries: Array[RLLauncherEntry]) -> RLLauncherEntry:
	for entry in entries:
		if entry.is_default():
			return entry
	return null


## The default entry of this editor; null when it has none.
static func default_of(context: RLEditorContext) -> RLLauncherEntry:
	return default_among(all(context))
