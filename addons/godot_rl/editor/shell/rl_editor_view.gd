@tool
@abstract
class_name RLEditorView
extends RefCounted
## One piece of the GodotRL editor UI that a host shows: a page of the GodotRL screen, a section of the Agent dock or
## of the Inspector, an entry of the run bar's Train menu, a Tools menu action. Each kind has its own base extending
## this; a view is one class_name script extending that base, found when the plugin loads (view_catalog.gd), so a new
## view is one new file and no host lists its views. A view builds its controls from the UI kit (editor/ui) and
## updates them when its data changes, never every frame.


## The view's name where the host shows one (a tab, a section header, a menu entry).
@abstract func title() -> String


# docs: hook
## Where the view goes among its host's views (lower first).
func order() -> int:
	return 0


# docs: hook
## An editor icon's name (EditorIcons) shown beside the title; empty for none.
func icon_name() -> StringName:
	return &""


# docs: hook
## False to leave the view out (for example a view that needs something this editor lacks).
func is_available(_context: RLEditorContext) -> bool:
	return true
