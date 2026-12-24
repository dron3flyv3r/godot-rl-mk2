@tool
extends AcceptDialog
## The network view in a window of its own: Show network from the Inspector opens it for the behavior being edited.
## Its size follows the editor's font size, at most most of the editor's window. Preloaded, no class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")
const RLNetworkView := preload("res://addons/godot_rl/editor/network/network_view.gd")
const RLNetworkDocument := preload("res://addons/godot_rl/editor/network/network_document.gd")

## In font sizes: 1300 x 900 px at the editor's default 14 px.
const SIZE_EM := Vector2(93.0, 64.0)
## The most of the editor's window it takes.
const MOST_OF_WINDOW := 0.9
const TITLE := "Network"

var view: RLNetworkView


func _init(context: RLEditorContext) -> void:
	title = TITLE
	ok_button_text = "Close"
	view = RLNetworkView.new(context)
	add_child(view)


## Opens the dialog on `document`, with the layer its problem names selected.
static func open(context: RLEditorContext, document: RLNetworkDocument) -> AcceptDialog:
	var dialog: AcceptDialog = load("res://addons/godot_rl/editor/network/network_dialog.gd").new(context)
	if not document.behavior.is_empty():
		dialog.title = "%s · %s" % [TITLE, document.behavior]
	context.host_dialog(dialog)
	dialog.view.show_document(document)
	dialog.popup_centered(dialog.wanted_size())
	return dialog


func wanted_size() -> Vector2i:
	var wanted := SIZE_EM * RLTheme.font_size(view) if view.is_inside_tree() else SIZE_EM * 14.0
	var parent := get_parent()
	var room := (parent as Control).get_viewport_rect().size * MOST_OF_WINDOW if parent is Control else wanted
	return Vector2i(wanted.min(room))
