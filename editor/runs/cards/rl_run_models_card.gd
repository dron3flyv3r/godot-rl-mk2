@tool
class_name RLRunModelsCard
extends RLRunCard
## The model files a run kept and its checkpoints, as a table: each row's kind, file and reward, and a button for every
## RLRunModelAction that applies to the row (Use… on a model, Resume on a checkpoint, ...), in the actions' order. A
## button that cannot run now is disabled with the reason as its tooltip. The rows are made again only when the run's
## files change; a training run's buttons follow the launcher.

const RunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")
const ModelRow := preload("res://addons/godot_rl/editor/runs/model_row.gd")
const ModelTable := preload("res://addons/godot_rl/editor/runs/cards/model_table.gd")
const EntryReading := preload("res://addons/godot_rl/editor/runs/cards/entry_reading.gd")
const ViewCatalog := preload("res://addons/godot_rl/editor/shell/view_catalog.gd")
const ChartMath := preload("res://addons/godot_rl/editor/ui/chart/chart_math.gd")

const CHECKPOINT := "Checkpoint"
const UNKNOWN := "—"

var table: ModelTable
var actions: Array[RLRunModelAction] = []
## The rows shown, in the table's order.
var rows: Array[ModelRow] = []

var _context: RLEditorContext
var _shown: RunEntry
var _row_paths := PackedStringArray()
## Per button: the action it runs and the row it runs on.
var _buttons: Array[Button] = []
var _button_actions: Array[RLRunModelAction] = []
var _button_rows: Array[ModelRow] = []


func title() -> String:
	return "Models"


func column() -> Column:
	return Column.RIGHT


func order() -> int:
	return 10


func follows_live_run() -> bool:
	return true


func is_relevant(entry: RunEntry) -> bool:
	return not entry.run.models().is_empty() or not entry.run.checkpoints().is_empty()


func build(context: RLEditorContext) -> Control:
	_context = context
	table = ModelTable.new()
	for view in ViewCatalog.create(RLRunModelAction, context):
		var action: RLRunModelAction = view
		actions.append(action)
		action.runs_changed.connect(_read_again)
	context.hub.launch_changed.connect(_update_buttons)
	return table


func fill(entry: RunEntry) -> void:
	var next := rows_of(entry.run)
	var paths := PackedStringArray(next.map(func(row: ModelRow) -> String: return _path_of(row)))
	if entry != _shown or paths != _row_paths:
		_shown = entry
		_row_paths = paths
		_show_rows(next, EntryReading.section(entry, RLRunProgress))
	else:
		_update_buttons()


## The run's model files (its kinds in order), then its checkpoints, oldest update first.
static func rows_of(run: RunFolder) -> Array[ModelRow]:
	var found: Array[ModelRow] = []
	for model in run.models():
		found.append(ModelRow.of_model(run, model))
	for path in run.checkpoints():
		var update: Variant = RunFolder.number_between(path.get_file(), RunFolder.CHECKPOINT_PREFIX, RunFolder.CHECKPOINT_EXTENSION)
		found.append(ModelRow.of_checkpoint(run, path, int(update)))
	return found


func _show_rows(next: Array[ModelRow], progress: RLRunProgress) -> void:
	table.clear_rows()
	rows = next
	_buttons.clear()
	_button_actions.clear()
	_button_rows.clear()
	for row in rows:
		var box := table.add_row(_kind_text(row), _path_of(row).get_file(), ProjectSettings.globalize_path(_path_of(row)),
				_reward_text(row, progress))
		for action in actions:
			if action.applies_to(row):
				var button := Button.new()
				button.text = action.title()
				button.pressed.connect(action.activate.bind(_context, row))
				box.add_child(button)
				_buttons.append(button)
				_button_actions.append(action)
				_button_rows.append(row)
	_update_buttons()


func _update_buttons() -> void:
	for i in _buttons.size():
		var enabled := _button_actions[i].is_enabled(_context, _button_rows[i])
		_buttons[i].disabled = not enabled
		_buttons[i].tooltip_text = _button_actions[i].tooltip(_context, _button_rows[i])


## An action changed the run's files: read them again.
func _read_again() -> void:
	if _shown == null:
		return
	_row_paths = PackedStringArray()
	fill(_shown)


static func _path_of(row: ModelRow) -> String:
	return row.checkpoint if row.is_checkpoint() else row.model.path


static func _kind_text(row: ModelRow) -> String:
	return "%s · update %d" % [CHECKPOINT, row.update] if row.is_checkpoint() else row.model.label()


static func _reward_text(row: ModelRow, progress: RLRunProgress) -> String:
	if row.is_checkpoint():
		return UNKNOWN
	var reward: Variant = row.model.kind.reward_of(progress)
	return ChartMath.value_label(float(reward)) if reward != null else UNKNOWN
