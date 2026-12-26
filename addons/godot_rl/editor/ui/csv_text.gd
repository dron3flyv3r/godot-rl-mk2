@tool
extends RefCounted
## Rows of values as CSV text that a spreadsheet or a script reads: numbers exact, a text with a comma, a quote or a line
## break in quotes. Preloaded, no class_name.

const NumberText := preload("res://addons/godot_rl/editor/ui/number_text.gd")
const LINE_END := "\n"


static func of(rows: Array) -> String:
	var lines := PackedStringArray()
	for row: Array in rows:
		lines.append(",".join(PackedStringArray(row.map(cell))))
	return LINE_END.join(lines)


static func cell(value: Variant) -> String:
	if value is float:
		return NumberText.exact(value)
	var text := str(value)
	if text.contains(",") or text.contains("\"") or text.contains("\n") or text.contains("\r"):
		return "\"%s\"" % text.replace("\"", "\"\"")
	return text
