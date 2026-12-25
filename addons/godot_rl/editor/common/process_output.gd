@tool
extends RefCounted
## What a process printed (the newest LIMIT characters), in whole lines: each source (its standard output, its errors)
## is held back until its line ends, so two sources never share a line and no character is cut. Preloaded, no class_name.

## The most text kept, in characters; older text is dropped.
const LIMIT := 1 << 20
const NEWLINE := 0x0A
## A line that starts an error, also one a worker printed.
const ERROR_LINE := "^(worker \\d+: )?((USER )?(SCRIPT )?ERROR:|FATAL:|Unhandled exception)"

var text := ""
## Source -> the bytes of its line that has not ended yet.
var _unfinished := {}
static var _error_line := RegEx.create_from_string(ERROR_LINE)


## Takes what `source` printed since the last call.
func add(source: int, bytes: PackedByteArray) -> void:
	var held: PackedByteArray = _unfinished.get(source, PackedByteArray())
	held.append_array(bytes)
	var end := held.rfind(NEWLINE) + 1
	_unfinished[source] = held.slice(end)
	_append(held.slice(0, end))


## Takes the last lines, which the process left without an end.
func finish() -> void:
	for source: int in _unfinished:
		var held: PackedByteArray = _unfinished[source]
		if not held.is_empty():
			held.append(NEWLINE)
			_append(held)
	_unfinished.clear()


func is_empty() -> bool:
	return text.is_empty()


## The newest lines, at most `count` of them.
func tail(count: int) -> PackedStringArray:
	var lines := text.strip_edges(false).split("\n", false)
	return lines.slice(maxi(lines.size() - count, 0))


## Which of `lines` belong to an error: the line that starts it and the indented ones under it.
static func error_lines(lines: PackedStringArray) -> Array[bool]:
	var marks: Array[bool] = []
	for line in lines:
		var goes_on: bool = not marks.is_empty() and marks[-1] and (line.begins_with(" ") or line.begins_with("\t"))
		marks.append(goes_on or starts_error(line))
	return marks


## The index of the last line that starts an error, or -1.
static func last_error(lines: PackedStringArray) -> int:
	for i in range(lines.size() - 1, -1, -1):
		if starts_error(lines[i]):
			return i
	return -1


static func starts_error(line: String) -> bool:
	return _error_line.search(line) != null


func _append(bytes: PackedByteArray) -> void:
	if not bytes.is_empty():
		text = (text + bytes.get_string_from_utf8().replace("\r", "")).right(LIMIT)
