@tool
extends RefCounted
## What a process printed (the newest LIMIT characters), in whole lines: each source (its standard output, its errors)
## is held back until its line ends, so two sources never share a line and no character is cut. A terminal's colour codes
## are left out. Preloaded, no class_name.

## The process printed `text`: whole lines, each with its end.
signal printed(text: String)

## The most text kept, in characters; older text is dropped.
const LIMIT := 1 << 20
const NEWLINE := 0x0A
const CARRIAGE_RETURN := 0x0D
## A line this long (in bytes) is not held back until it ends.
const LONGEST_HELD := 1 << 16
## A line that starts an error, also one a worker printed.
const ERROR_LINE := "^(worker \\d+: )?((USER )?(SCRIPT )?ERROR:|FATAL:|Fatal error\\.|Unhandled exception)"
## What a terminal reads as a colour or a style.
const STYLE_CODE := "\\x1b\\[[0-9;]*m"

var text := ""
## Source -> the bytes of its line that has not ended yet.
var _unfinished := {}

static var _style_code := RegEx.create_from_string(STYLE_CODE)
static var _error_line := RegEx.create_from_string(ERROR_LINE)


## Takes what `source` printed since the last call.
func add(source: int, bytes: PackedByteArray) -> void:
	var held: PackedByteArray = _unfinished.get(source, PackedByteArray())
	held.append_array(bytes)
	var end := _end_of_lines(held)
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


## Which of `lines` belong to an error: the line that starts it and the indented ones under it. `in_error`: the line before
## them belongs to one.
static func error_lines(lines: PackedStringArray, in_error := false) -> Array[bool]:
	var marks: Array[bool] = []
	for line in lines:
		var goes_on := in_error and (line.begins_with(" ") or line.begins_with("\t"))
		in_error = goes_on or starts_error(line)
		marks.append(in_error)
	return marks


## The index of the last line that starts an error, or -1.
static func last_error(lines: PackedStringArray) -> int:
	for i in range(lines.size() - 1, -1, -1):
		if starts_error(lines[i]):
			return i
	return -1


static func starts_error(line: String) -> bool:
	return _error_line.search(line) != null


## Where the part of `held` that can be read ends: after its last line (a progress bar ends its lines with a carriage
## return), or before the last whole character of a line too long to wait for.
static func _end_of_lines(held: PackedByteArray) -> int:
	var end := maxi(held.rfind(NEWLINE), held.rfind(CARRIAGE_RETURN)) + 1
	if held.size() - end <= LONGEST_HELD:
		return end
	end = held.size() - 1
	while end > 0 and held[end] & 0xC0 == 0x80:
		end -= 1
	return end


func _append(bytes: PackedByteArray) -> void:
	if bytes.is_empty():
		return
	var zero := bytes.find(0)
	while zero >= 0:
		bytes[zero] = 0x20
		zero = bytes.find(0, zero + 1)
	var added := _style_code.sub(bytes.get_string_from_utf8(), "", true).replace("\r\n", "\n").replace("\r", "\n")
	text = (text + added).right(LIMIT)
	printed.emit(added)
