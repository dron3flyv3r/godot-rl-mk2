@tool
extends RefCounted
## The text of one line of a script, as the network view quotes the line that made a layer. Preloaded, no class_name.


## Line `line` (1 is the first) of the file at `path`, stripped; empty when the file or the line is not there.
static func line_of(path: String, line: int) -> String:
	if line < 1 or not FileAccess.file_exists(path):
		return ""
	var file := FileAccess.open(path, FileAccess.READ)
	if file == null:
		return ""
	for i in line - 1:
		if file.eof_reached():
			return ""
		file.get_line()
	return file.get_line().strip_edges()
