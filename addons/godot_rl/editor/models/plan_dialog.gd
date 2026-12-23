@tool
@abstract
class_name RLPlanDialog
extends ConfirmationDialog
## The frame of every form dialog that performs a plan (RLPlan) when confirmed (Use Model, Export, + Chart): a column of
## captioned rows and other content, dim notes, a line for what is wrong, and OK disabled while the plan has a problem.
## A subclass adds its rows, calls refresh() when a choice changes and says what its plan is. Confirming performs the
## plan; a problem it reports keeps the dialog open and shown.

const DialogFit := preload("res://addons/godot_rl/editor/ui/dialog_fit.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

## The note under a dialog that would replace a file.
const OVERWRITES := "A file is already there and will be replaced."

## The plan was performed with no problem.
signal performed(plan: RLPlan)

var context: RLEditorContext
## The dialog's width and the width of its captions, in text lines.
var width_in_lines := 42.0
var caption_width_in_lines := 6.0
var problem_label := Label.new()
## Dim lines under the rows.
var note_label := Label.new()

var _column := VBoxContainer.new()
var _wrapping: Array[Label] = [problem_label, note_label]
var _captions: Array[Label] = []
var _dim: Array[Label] = [note_label]


## The plan the dialog's choices make.
@abstract func plan() -> RLPlan


func _init(context_: RLEditorContext = null) -> void:
	context = context_
	exclusive = true
	dialog_hide_on_ok = false
	get_label().visible = false
	add_child(_column)
	problem_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	note_label.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	confirmed.connect(_perform)
	canceled.connect(queue_free)


## A row of `caption` and `control`; returns the row, to show or hide it.
func add_row(caption: String, control: Control) -> HBoxContainer:
	var row := HBoxContainer.new()
	var caption_label := Label.new()
	caption_label.text = caption
	_captions.append(caption_label)
	row.add_child(caption_label)
	control.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	row.add_child(control)
	_column.add_child(row)
	return row


## Adds content that is not a captioned row (a kind's own form), taking the room left.
func add_content(control: Control) -> void:
	control.size_flags_vertical = Control.SIZE_EXPAND_FILL
	_column.add_child(control)


## Puts the notes and the problem under the rows; call once the rows are added.
func finish_rows() -> void:
	_column.add_child(note_label)
	_column.add_child(problem_label)


## A small dim label over a column of the dialog's content.
func make_heading(text: String) -> Label:
	var heading := Label.new()
	heading.text = text
	_dim.append(heading)
	return heading


## Shows the dialog in the editor.
func open() -> void:
	context.host_dialog(self)
	for label in _dim:
		label.add_theme_color_override(&"font_color", RLTheme.dim_text(label))
	problem_label.add_theme_color_override(&"font_color", RLTheme.error(problem_label))
	var width := RLTheme.line_height(_column, width_in_lines)
	for label in _wrapping:
		label.custom_minimum_size.x = width
	for caption in _captions:
		caption.custom_minimum_size.x = RLTheme.line_height(_column, caption_width_in_lines)
	refresh()
	popup_centered(Vector2i(ceili(width), 0))
	_fit_later()


## Reads the plan again: the problem shows and OK is enabled only without one.
func refresh() -> void:
	var problem := plan().problem()
	problem_label.text = problem
	problem_label.visible = not problem.is_empty()
	note_label.visible = not note_label.text.is_empty()
	get_ok_button().disabled = not problem.is_empty()
	_fit_later()


## Shrinks the dialog to its content once the wrapping labels have been laid out (they know their height a frame late),
## centred again.
func _fit_later() -> void:
	DialogFit.fit_later(self)


func _perform() -> void:
	var made := plan()
	var problems: Array[RLDiagnostic] = made.perform(context)
	if problems.is_empty():
		performed.emit(made)
		hide()
		queue_free()
		return
	problem_label.text = "\n".join(problems.map(func(p: RLDiagnostic) -> String: return p.format()))
	problem_label.visible = true
	_fit_later()
