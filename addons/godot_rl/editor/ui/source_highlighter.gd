@tool
extends CodeHighlighter
## Light colours for source text in any language: comments, strings and numbers, no keywords. Preloaded, no class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")
const HASH_COMMENT := "#"
const SLASH_COMMENT := "//"
## The file types whose comments start with two slashes; any other starts them with a hash.
const SLASH_LANGUAGES: Array[String] = ["cs", "c", "h", "cpp", "hpp", "js", "ts", "java", "rs", "go", "swift", "kt", "gdshader", "glsl", "hlsl"]


func _init(control: Control, file_name: String) -> void:
	var text := RLTheme.text(control)
	symbol_color = text
	function_color = text
	member_variable_color = text
	number_color = RLTheme.accent(control)
	var comment := SLASH_COMMENT if SLASH_LANGUAGES.has(file_name.get_extension().to_lower()) else HASH_COMMENT
	add_color_region(comment, "", RLTheme.dim_text(control), true)
	for quote: String in ["\"\"\"", "\"", "'"]:
		add_color_region(quote, quote, RLTheme.success(control))
