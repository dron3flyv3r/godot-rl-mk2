@tool
extends RefCounted
## The project's chart layout (RLChartLayout) and its file: read from `path` when made, saved there after every change
## (its folder made on the first save, then the editor scans for it), and read again by refresh_from_disk() when the
## file changed on disk (another user's commit was pulled, another Charts tab saved it), which the Charts tab calls when
## it is shown and while it is on screen. reset() removes the file: no file is the default layout. A file that cannot be
## read is never written over (it may hold charts of a kind not installed here, or an entry of such a kind among the
## others): changes then show until the tab is made again, and only Reset removes it. Entries are found by their id,
## so an edit still lands after the layout was read again meanwhile. Preloaded, no class_name.

## The layout changed: by a change made here, or read again from the file.
signal changed()

const UNREADABLE := "The chart layout %s cannot be read; the Charts tab shows the default charts and leaves the file as it is."
const KEPT := "The chart layout %s could not be read, so it is not saved over; the change is shown here only."

var path: String
var layout := RLChartLayout.new()

var _context: RLEditorContext
## The file's MD5 when it was last read or written; empty while there is no file.
var _md5 := ""
var _unreadable := false


## `path` is RLChartLayout.PATH in the editor (tests give one of their own); `context` lets the editor see the file.
func _init(path_ := RLChartLayout.PATH, context: RLEditorContext = null) -> void:
	path = path_
	_context = context
	_read()


## Reads the file again when it differs from what was last read or written; true when it did (changed was emitted).
func refresh_from_disk() -> bool:
	if _disk_md5() == _md5:
		return false
	_read()
	changed.emit()
	return true


## Adds `entry` at the end, naming it when it has no id yet.
func add(entry: RLChartEntry) -> void:
	if entry.id.is_empty():
		entry.id = _new_id()
	layout.entries.append(entry)
	_save()


## Puts `edited` (an edited copy) where the entry with its id is. The layout may have been read again since the copy was
## made; an entry that is gone from it (removed elsewhere) is added again, never is the edit dropped.
func replace(edited: RLChartEntry) -> void:
	var at := _index_of(edited)
	if at < 0:
		add(edited)
		return
	layout.entries[at] = edited
	_save()


func remove(entry: RLChartEntry) -> void:
	var at := _index_of(entry)
	if at >= 0:
		layout.entries.remove_at(at)
		_save()


func move(entry: RLChartEntry, group: RLMetric.RLMetricGroup) -> void:
	var at := _index_of(entry)
	if at >= 0:
		layout.entries[at].group = group
		_save()


## Hides the built-in chart of the metric `metric_name`.
func hide_chart(metric_name: StringName) -> void:
	if not layout.hidden.has(metric_name):
		layout.hidden.append(metric_name)
		_save()


## Shows the built-in chart of the metric `metric_name` again.
func unhide_chart(metric_name: StringName) -> void:
	if layout.hidden.has(metric_name):
		layout.hidden.erase(metric_name)
		_save()


func is_hidden(metric_name: StringName) -> bool:
	return layout.hidden.has(metric_name)


## Back to the default charts: the file is removed (an unreadable one too: the user asked for the defaults).
func reset() -> void:
	layout = RLChartLayout.new()
	_unreadable = false
	if FileAccess.file_exists(path):
		DirAccess.remove_absolute(path)
		_md5 = ""
		_tell_editor()
	changed.emit()


func _read() -> void:
	layout = RLChartLayout.new()
	_unreadable = false
	_md5 = _disk_md5()
	if _md5.is_empty():
		return
	var loaded := ResourceLoader.load(path, "", ResourceLoader.CACHE_MODE_IGNORE)
	if loaded is RLChartLayout:
		layout = loaded
		var known: Array[RLChartEntry] = []
		for entry in layout.entries:
			if entry == null:
				_unreadable = true
			else:
				known.append(entry)
				if entry.id.is_empty():
					entry.id = _new_id()
		layout.entries = known
		if _unreadable:
			RLLog.warn(UNREADABLE % path)
	else:
		_unreadable = true
		RLLog.warn(UNREADABLE % path)


func _index_of(entry: RLChartEntry) -> int:
	for i in layout.entries.size():
		if layout.entries[i].id == entry.id:
			return i
	return -1


func _new_id() -> String:
	return "%08x%08x" % [randi(), randi()]


func _save() -> void:
	if _unreadable:
		RLLog.warn(KEPT % path)
	else:
		DirAccess.make_dir_recursive_absolute(path.get_base_dir())
		ResourceSaver.save(layout, path)
		_md5 = _disk_md5()
		_tell_editor()
	changed.emit()


func _disk_md5() -> String:
	return FileAccess.get_md5(path) if FileAccess.file_exists(path) else ""


func _tell_editor() -> void:
	if _context != null:
		_context.scan_files()
