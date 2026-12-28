@tool
extends RefCounted
## The colour of a text's tone in a result. Preloaded, no class_name.

const RLTextResult := preload("res://addons/godot_rl/editor/tools/results/text_result.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")


## `normal` is the colour of a text without a tone.
static func of(control: Control, tone: RLTextResult.RLTextTone, normal: Color) -> Color:
	match tone:
		RLTextResult.RLTextTone.GOOD:
			return RLTheme.success(control)
		RLTextResult.RLTextTone.WARNING:
			return RLTheme.warning(control)
		RLTextResult.RLTextTone.PROBLEM:
			return RLTheme.error(control)
		RLTextResult.RLTextTone.NOTE:
			return RLTheme.dim_text(control)
	return normal


static func of_all(control: Control, tones: Array, normal: Color) -> PackedColorArray:
	var colors := PackedColorArray()
	for tone: RLTextResult.RLTextTone in tones:
		colors.append(of(control, tone, normal))
	return colors
