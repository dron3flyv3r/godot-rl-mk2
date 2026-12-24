@tool
class_name RLRunFilesCard
extends RLRunGridCard
## The files a run kept: its folder, its metrics, its models and checkpoints, and a row for every other file or folder
## in it (what an extension writes there shows with no edit here), with a button that opens the folder in the system's
## file manager. Read again whenever the run moved, so a training run's files grow here.

const RLRunFolder := preload("res://addons/godot_rl/editor/common/run_folder.gd")
const RunText := preload("res://addons/godot_rl/editor/runs/run_text.gd")

enum RLRow { FOLDER, METRICS, MODELS, CHECKPOINTS }

const CAPTIONS := {
	RLRow.FOLDER: "Folder",
	RLRow.METRICS: "Metrics",
	RLRow.MODELS: "Models",
	RLRow.CHECKPOINTS: "Checkpoints",
}
const ORDER: Array[RLRow] = [RLRow.FOLDER, RLRow.METRICS, RLRow.MODELS, RLRow.CHECKPOINTS]
const SHOW_FOLDER := "Show in file manager"
const NONE := "none"
const SEPARATOR := " · "
## Files beside a run's own that the editor makes (Godot's import and uid files), never listed.
const EDITOR_SUFFIXES: Array[String] = [".import", ".uid"]

var show_button: Button

var _context: RLEditorContext
var _shown: RLRunEntry
var _shown_revision := -1
## The names of the other files and folders listed now, so a row of one that is gone can be removed.
var _other_names := PackedStringArray()


func title() -> String:
	return "Files"


func column() -> RLColumn:
	return RLColumn.RIGHT


func order() -> int:
	return 30


func build_body(context: RLEditorContext) -> Control:
	_context = context
	var column_box := VBoxContainer.new()
	column_box.add_child(super(context))
	show_button = Button.new()
	show_button.text = SHOW_FOLDER
	show_button.size_flags_horizontal = Control.SIZE_SHRINK_BEGIN
	show_button.pressed.connect(func() -> void:
		if _shown != null:
			_context.show_in_file_manager(_shown.run.path))
	column_box.add_child(show_button)
	return column_box


func show(entry: RLRunEntry) -> void:
	if entry == _shown and entry.revision == _shown_revision:
		return
	_shown = entry
	_shown_revision = entry.revision
	var run := entry.run
	grid.set_value(CAPTIONS[RLRow.FOLDER], _context.runs.display_path(run), ProjectSettings.globalize_path(run.path))
	var metrics := run.metrics_path()
	set_or_remove(CAPTIONS[RLRow.METRICS], "%s%s%s" % [RLRunFolder.METRICS, SEPARATOR, RunText.size(_size_of(metrics))] if FileAccess.file_exists(metrics) else "")
	var models := run.models()
	var bytes := 0
	for model in models:
		bytes += _size_of(model.path)
	set_or_remove(CAPTIONS[RLRow.MODELS], "%s%s%s" % [_files_word(models.size()), SEPARATOR, RunText.size(bytes)] if not models.is_empty() else "")
	var checkpoints := run.checkpoints().size()
	grid.set_value(CAPTIONS[RLRow.CHECKPOINTS], str(checkpoints) if checkpoints > 0 else NONE)
	var others := other_files(run)
	for name in _other_names:
		if not others.has(name):
			grid.remove_row(name)
	_other_names = others
	for name in others:
		var path := run.of(name)
		grid.set_value(name, _files_word(DirAccess.get_files_at(path).size()) if DirAccess.dir_exists_absolute(path) else RunText.size(_size_of(path)))
	grid.arrange(ORDER, CAPTIONS)


## The names of the files and folders in the run's folder that are not its run.json, metrics, models or checkpoints.
static func other_files(run: RLRunFolder) -> PackedStringArray:
	var known := PackedStringArray([RLRunFolder.RUN_JSON, RLRunFolder.METRICS, RLRunFolder.CHECKPOINTS])
	for model in run.models():
		known.append(model.path.get_file())
	var found := PackedStringArray()
	if not DirAccess.dir_exists_absolute(run.path):
		return found
	var names := DirAccess.get_files_at(run.path)
	names.append_array(DirAccess.get_directories_at(run.path))
	for name in names:
		if not known.has(name) and not name.begins_with(".") and not EDITOR_SUFFIXES.any(func(suffix: String) -> bool: return name.ends_with(suffix)):
			found.append(name)
	return found


static func _size_of(path: String) -> int:
	var file := FileAccess.open(path, FileAccess.READ)
	return file.get_length() if file != null else 0


static func _files_word(count: int) -> String:
	return "1 file" if count == 1 else "%d files" % count
