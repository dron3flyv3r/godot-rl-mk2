@tool
class_name RLRunModelsCard
extends RLRunCard
## The model files a run kept (of every kind that is_listed_in_models_card()) and its checkpoints, as a table: each
## row's kind, file and reward, and an ActionBar of every RLRunModelAction (Use… on a model, Resume on a checkpoint,
## ...), in the actions' order; an action that cannot run now is disabled with the reason as its tooltip. The rows are
## made again only when the run's files change; the rewards follow the run as it trains, the buttons the launcher.

const RunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")
const ModelRow := preload("res://addons/godot_rl/editor/runs/model_row.gd")
const ModelTable := preload("res://addons/godot_rl/editor/runs/cards/model_table.gd")
const ActionBar := preload("res://addons/godot_rl/editor/ui/action_bar.gd")
const ViewCatalog := preload("res://addons/godot_rl/editor/shell/view_catalog.gd")
const ChartMath := preload("res://addons/godot_rl/editor/ui/chart/chart_math.gd")

const CHECKPOINT := "Checkpoint"
const UNKNOWN := "—"

var table: ModelTable
var actions: Array[RLAction] = []
## The rows shown, in the table's order, and the ActionBar of each.
var rows: Array[ModelRow] = []
var bars: Array[ActionBar] = []

var _context: RLEditorContext
var _shown: RunEntry
var _row_paths := PackedStringArray()
## How often the run folder was scanned for rows (a run is scanned once per revision, however often the card asks).
var scan_count := 0
var _scanned: RunEntry
var _scanned_revision := -1
var _scanned_rows: Array[ModelRow] = []


func title() -> String:
	return "Models"


func column() -> Column:
	return Column.RIGHT


func order() -> int:
	return 10


func is_relevant(entry: RunEntry) -> bool:
	return not _rows_of_revision(entry).is_empty()


func build_body(context: RLEditorContext) -> Control:
	_context = context
	table = ModelTable.new()
	for view in ViewCatalog.create(RLRunModelAction, context):
		actions.append(view as RLRunModelAction)
	context.hub.launch_changed.connect(_update_buttons)
	return table


func show(entry: RunEntry) -> void:
	var next := _rows_of_revision(entry)
	var paths := PackedStringArray(next.map(func(row: ModelRow) -> String: return row.path()))
	if entry != _shown or paths != _row_paths:
		_shown = entry
		_row_paths = paths
		_show_rows(next)
	else:
		_update_rewards()
		_update_buttons()


## The run's model files (its kinds in order, those listed on this card), then its checkpoints, oldest update first.
static func rows_of(entry: RunEntry) -> Array[ModelRow]:
	var found: Array[ModelRow] = []
	for model in entry.run.models():
		if model.kind.is_listed_in_models_card():
			found.append(ModelRow.of_model(entry, model))
	for path in entry.run.checkpoints():
		var update: Variant = RunFolder.number_between(path.get_file(), RunFolder.CHECKPOINT_PREFIX, RunFolder.CHECKPOINT_EXTENSION)
		found.append(ModelRow.of_checkpoint(entry, path, int(update)))
	return found


## The rows of the run as of its revision: the folder is scanned again only when the run moved.
func _rows_of_revision(entry: RunEntry) -> Array[ModelRow]:
	if entry != _scanned or entry.revision != _scanned_revision:
		_scanned = entry
		_scanned_revision = entry.revision
		_scanned_rows = rows_of(entry)
		scan_count += 1
	return _scanned_rows


func _show_rows(next: Array[ModelRow]) -> void:
	table.clear_rows()
	rows = next
	bars.clear()
	var progress := _shown.progress()
	for row in rows:
		var bar := ActionBar.new(_context, actions)
		bar.show_subject(row)
		bars.append(bar)
		table.add_row(_kind_text(row), row.path().get_file(), ProjectSettings.globalize_path(row.path()), _reward_text(row, progress), bar)


func _update_rewards() -> void:
	var progress := _shown.progress()
	for i in rows.size():
		table.set_cell(i, ModelTable.Column.REWARD, _reward_text(rows[i], progress))


func _update_buttons() -> void:
	for bar in bars:
		bar.refresh()


static func _kind_text(row: ModelRow) -> String:
	return "%s · update %d" % [CHECKPOINT, row.update] if row.is_checkpoint() else row.model.label()


static func _reward_text(row: ModelRow, progress: RLRunProgress) -> String:
	if row.is_checkpoint():
		return UNKNOWN
	var reward: Variant = row.model.kind.reward_of(progress)
	return ChartMath.value_label(float(reward)) if reward != null else UNKNOWN
