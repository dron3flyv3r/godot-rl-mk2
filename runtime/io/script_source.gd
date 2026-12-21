@tool
extends RefCounted
## What runnable_scripts.gd reads in a GDScript's source, once per version of it: the scripts it preloads or extends by
## path, the names it uses that may be global classes, and its text as a @tool copy whose paths name other files.
## Only code counts: a path or a name in a string or a comment is left as it is. Preloaded, no class_name.

## On the first line, before what is there: no line moves.
const TOOL_ANNOTATION := "@tool "
## The copy has no class name of its own: the original already holds it. Annotations before it on its line stay (group 1).
const CLASS_NAME := r"(?m)^((?:@\w+(?:\([^)\n]*\))?[ \t]+)*)class_name[ \t]+\w+[ \t]*"
## A path a script reads: preload("block.gd"), extends "base.gd" (group 2: in double quotes, group 3: in single quotes).
const SCRIPT_PATH := "(\\bpreload\\s*\\(\\s*|\\bextends\\s+)(?:\"([^\"\\n]*)\"|'([^'\\n]*)')"
## The script's own extends by class name (group 1), at the start of a line.
const EXTENDS_CLASS := r"(?m)^extends[ \t]+([A-Za-z_]\w*)\b"
## A name that may be a global class.
const CLASS_REFERENCE := r"\b[A-Z]\w*\b"

static var _class_name := RegEx.create_from_string(CLASS_NAME)
static var _script_path := RegEx.create_from_string(SCRIPT_PATH)
static var _extends_class := RegEx.create_from_string(EXTENDS_CLASS)
static var _class_reference := RegEx.create_from_string(CLASS_REFERENCE)

## The source this was read from.
var source := ""
## The absolute path of each file the code preloads or extends by path.
var paths := PackedStringArray()
## Each name the code uses that may be a global class.
var class_names := PackedStringArray()


static func of(script: Script) -> RefCounted:
	var read := new()
	read.source = script.source_code
	var code := code_mask(read.source)
	var folder := script.resource_path.get_base_dir()
	for found in _script_path.search_all(read.source):
		if code[found.get_start()] == 1:
			read.paths.append(absolute(found.get_string(_quoted_group(found)), folder))
	for found in _class_reference.search_all(read.source):
		if code[found.get_start()] == 1 and not read.class_names.has(found.get_string()):
			read.class_names.append(found.get_string())
	return read


## `path` from `folder` when it is relative; a uid:// path as the file it names.
static func absolute(path: String, folder: String) -> String:
	if path.begins_with("uid://"):
		var id := ResourceUID.text_to_id(path)
		return ResourceUID.get_id_path(id) if ResourceUID.has_id(id) else path
	if path.contains("://"):
		return path
	return folder.path_join(path).simplify_path()


## The @tool copy of `script`'s source: no class_name, each path it reads absolute, and a path or the extends of a
## script in `copies` (original -> its copy's file) naming that copy's file. Lines keep their numbers.
static func copy_text(script: GDScript, copies: Dictionary) -> String:
	var text := _class_name.sub(script.source_code, "$1", true)
	var code := code_mask(text)
	var folder := script.resource_path.get_base_dir()
	var replacements: Array[Array] = []
	for found in _script_path.search_all(text):
		if code[found.get_start()] == 0:
			continue
		var group := _quoted_group(found)
		var path := absolute(found.get_string(group), folder)
		replacements.append([found.get_start(group), found.get_end(group), copies.get(script_at(path), path)])
	var base := script.get_base_script()
	var named := _extends_class.search(text)
	if copies.has(base) and named != null and code[named.get_start()] == 1:
		replacements.append([named.get_start(1), named.get_end(1), "\"%s\"" % copies[base]])
	replacements.sort_custom(func(a: Array, b: Array) -> bool: return a[0] < b[0])
	var out := ""
	var cursor := 0
	for replacement in replacements:
		out += text.substr(cursor, replacement[0] - cursor) + replacement[2]
		cursor = replacement[1]
	return TOOL_ANNOTATION + out + text.substr(cursor)


## 1 for each character of `text` that is code, 0 inside a string or a comment.
static func code_mask(text: String) -> PackedByteArray:
	var mask := PackedByteArray()
	mask.resize(text.length())
	var at := 0
	while at < text.length():
		var character := text.unicode_at(at)
		if character == 0x23:
			at = _line_end(text, at)
		elif character == 0x22 or character == 0x27:
			at = _string_end(text, at)
		else:
			mask[at] = 1
			at += 1
	return mask


## The script at `path`, or null when it is no GDScript file.
static func script_at(path: String) -> Script:
	if path.get_extension() != "gd" or not ResourceLoader.exists(path):
		return null
	return load(path)


static func _quoted_group(found: RegExMatch) -> int:
	return 2 if found.get_start(2) >= 0 else 3


static func _line_end(text: String, at: int) -> int:
	var end := text.find("\n", at)
	return text.length() if end < 0 else end


## Where the string that starts at `at` ends (after its closing quote): '…', "…", '''…''' or """…""".
static func _string_end(text: String, at: int) -> int:
	var quote := text.substr(at, 1)
	if text.substr(at, 3) == quote.repeat(3):
		quote = quote.repeat(3)
	var cursor := at + quote.length()
	while cursor < text.length():
		if text.unicode_at(cursor) == 0x5C:
			cursor += 2
		elif text.substr(cursor, quote.length()) == quote:
			return cursor + quote.length()
		elif quote.length() == 1 and text.unicode_at(cursor) == 0x0A:
			return cursor
		else:
			cursor += 1
	return text.length()
