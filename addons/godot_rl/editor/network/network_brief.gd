@tool
extends PanelContainer
## A network in a few lines, with a button that shows it whole: what the source says about it, what to be wary of in it,
## its weights, inputs and memory, or why it cannot be built. The Inspector's network card, the run's Overview card and a model's Details card
## show one. Preloaded, no class_name.

signal show_requested()

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")
const RLNetworkDocument := preload("res://addons/godot_rl/editor/network/network_document.gd")
const RLNetworkWords := preload("res://addons/godot_rl/editor/network/network_words.gd")
const RLProblemPanel := preload("res://addons/godot_rl/editor/network/problem_panel.gd")
const WarningLine := preload("res://addons/godot_rl/editor/ui/warning_line.gd")

const SHOW_NETWORK := "Show network"

var description_label := Label.new()
var facts_label := Label.new()
var note_label := Label.new()
var warning_line := WarningLine.new()
var problem_panel: RLProblemPanel
var show_button := Button.new()
var document: RLNetworkDocument

var _panel := StyleBoxFlat.new()


func _init(context: RLEditorContext) -> void:
	var column := VBoxContainer.new()
	add_child(column)
	for label in [description_label, note_label]:
		label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
		label.custom_minimum_size.x = 1.0
		column.add_child(label)
	column.add_child(warning_line)
	facts_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	facts_label.custom_minimum_size.x = 1.0
	column.add_child(facts_label)
	problem_panel = RLProblemPanel.new(context)
	problem_panel.visible = false
	column.add_child(problem_panel)
	show_button.text = SHOW_NETWORK
	show_button.size_flags_horizontal = Control.SIZE_SHRINK_BEGIN
	show_button.pressed.connect(show_requested.emit)
	column.add_child(show_button)


## Shows `next`; null with `note` saying why there is nothing to show.
func show_document(next: RLNetworkDocument, note := "") -> void:
	document = next
	note_label.text = note
	note_label.visible = next == null and not note.is_empty()
	description_label.visible = next != null and not next.description.is_empty()
	facts_label.visible = next != null and next.has_nodes() and next.problem == null
	show_button.visible = next != null and (next.has_nodes() or next.problem != null)
	problem_panel.show_problem(next)
	warning_line.say(next.warning if next != null else "")
	if next == null:
		return
	description_label.text = next.description
	if next.has_nodes():
		facts_label.text = RLNetworkWords.brief(next)


func _notification(what: int) -> void:
	if what != NOTIFICATION_THEME_CHANGED:
		return
	var fill := RLTheme.color(self, &"dark_color_2")
	if _panel.bg_color != fill:
		_panel.bg_color = fill
		_panel.set_corner_radius_all(get_theme_constant(&"corner_radius", &"Button"))
		_panel.set_content_margin_all(float(get_theme_constant(&"separation", &"BoxContainer") + 6))
	if get_theme_stylebox(&"panel") != _panel:
		add_theme_stylebox_override(&"panel", _panel)
	facts_label.add_theme_color_override(&"font_color", RLTheme.dim_text(self))
	note_label.add_theme_color_override(&"font_color", RLTheme.dim_text(self))
