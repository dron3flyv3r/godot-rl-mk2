@tool
extends "res://addons/godot_rl/editor/tools/results/container_view.gd"
## One card at a time, with buttons to the one before and after. Only the card in view is made; a newer tree keeps the page.

const PagesResult := preload("res://addons/godot_rl/editor/tools/results/pages_result.gd")
const NoteLabel := preload("res://addons/godot_rl/editor/ui/note_label.gd")
const RLIconButton := preload("res://addons/godot_rl/editor/ui/icon_button.gd")

const NO_PAGES := "No pages yet."
const PLACE := "%d of %d"

var page := 0
var back := RLIconButton.new(&"Back", "<", "Previous page")
var forward := RLIconButton.new(&"Forward", ">", "Next page")

var _pages := []
var _stepper := HBoxContainer.new()
var _place := Label.new()
var _note := NoteLabel.new()


func _init() -> void:
	back.pressed.connect(func() -> void: go_to(page - 1))
	forward.pressed.connect(func() -> void: go_to(page + 1))
	for control: Control in [back, _place, forward]:
		_stepper.add_child(control)
	box = VBoxContainer.new()
	box.size_flags_vertical = Control.SIZE_EXPAND_FILL
	for control: Control in [_stepper, box, _note]:
		add_child(control)


func _show_tree() -> void:
	_pages = tree[PagesResult.RLKeys.ITEMS]
	page = clampi(page, 0, maxi(_pages.size() - 1, 0))
	_show_page()


func go_to(next: int) -> void:
	page = clampi(next, 0, maxi(_pages.size() - 1, 0))
	show_views([])
	_show_page()


func look_like(other: VBoxContainer) -> void:
	go_to(other.page)
	super(other)


func _show_page() -> void:
	show_views(_pages.slice(page, page + 1))
	_stepper.visible = not _pages.is_empty()
	_place.text = PLACE % [page + 1, _pages.size()]
	back.disabled = page == 0
	forward.disabled = page >= _pages.size() - 1
	_note.say(NO_PAGES if _pages.is_empty() else "")
	fill_height(any_fills_height())
