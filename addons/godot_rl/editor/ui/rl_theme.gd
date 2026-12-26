@tool
extends RefCounted
## The editor's look for GodotRL's own drawing, read from the theme a control sits under: inside the editor that is the
## editor's theme (colors of type "Editor", fonts of type "EditorFonts", icons of type "EditorIcons"), so the views
## follow the user's theme; nothing here holds a colour or size of its own. Run colours are derived from the editor's
## accent: the accent first, then hues around the colour wheel at its saturation and value. Preloaded, no class_name.

const EDITOR := &"Editor"
const EDITOR_FONTS := &"EditorFonts"
const EDITOR_ICONS := &"EditorIcons"
## The golden angle as a share of a turn: consecutive run hues sit as far apart as they can.
const HUE_STEP := 0.381966
## How far round the colour wheel from the accent the memory colour is.
const MEMORY_HUE_SHIFT := 0.15


static func color(control: Control, name: StringName) -> Color:
	return control.get_theme_color(name, EDITOR)


static func accent(control: Control) -> Color:
	return color(control, &"accent_color")


static func text(control: Control) -> Color:
	return color(control, &"font_color")


## Captions and secondary text.
static func dim_text(control: Control) -> Color:
	return color(control, &"font_readonly_color")


static func success(control: Control) -> Color:
	return color(control, &"success_color")


static func warning(control: Control) -> Color:
	return color(control, &"warning_color")


static func error(control: Control) -> Color:
	return color(control, &"error_color")


## The background of fields and plots (the darkest panel colour).
static func field(control: Control) -> Color:
	return color(control, &"dark_color_3")


## Chart grid lines and separators.
static func grid(control: Control) -> Color:
	return color(control, &"separator_color")


## A layer that keeps memory between decisions (the network view's loop mark): a violet a fifth of a turn round from the
## accent, at its saturation and value.
static func memory(control: Control) -> Color:
	var base := accent(control)
	return Color.from_hsv(fposmod(base.h + MEMORY_HUE_SHIFT, 1.0), maxf(base.s, 0.35), maxf(base.v, 0.75), 1.0)


## A lesson change in a chart.
static func lesson(control: Control) -> Color:
	return warning(control)


## Run `index`'s colour, the same in every chart, list and legend.
static func run(control: Control, index: int) -> Color:
	var base := accent(control)
	var hue := fposmod(base.h + HUE_STEP * index, 1.0)
	return Color.from_hsv(hue, maxf(base.s, 0.45), maxf(base.v, 0.75), 1.0)


## The hue across the colour wheel from run 0's, as strong: the other end of a scale with two sides.
static func opposite(control: Control) -> Color:
	var base := run(control, 0)
	return Color.from_hsv(fposmod(base.h + 0.5, 1.0), base.s, base.v, 1.0)


static func icon(control: Control, name: StringName) -> Texture2D:
	return control.get_theme_icon(name, EDITOR_ICONS)


static func has_icon(control: Control, name: StringName) -> bool:
	return control.has_theme_icon(name, EDITOR_ICONS)


## The editor's icon `name` where the theme has it (in the editor), else null: a control then shows its fallback text.
## An empty name is no icon.
static func icon_or_null(control: Control, name: StringName) -> Texture2D:
	return icon(control, name) if not name.is_empty() and has_icon(control, name) else null


static func font(control: Control) -> Font:
	return control.get_theme_font(&"main", EDITOR_FONTS)


static func mono_font(control: Control) -> Font:
	return control.get_theme_font(&"source", EDITOR_FONTS)


static func bold_font(control: Control) -> Font:
	return control.get_theme_font(&"bold", EDITOR_FONTS)


static func font_size(control: Control) -> int:
	return control.get_theme_font_size(&"main_size", EDITOR_FONTS)



## The width `label` needs to show `shown` whole: the text in the label's font and its box's side margins (the editor's
## labels have margins of their own).
static func label_width(label: Label, shown: String) -> float:
	var font_ := label.get_theme_font(&"font")
	var text_width := font_.get_string_size(shown, HORIZONTAL_ALIGNMENT_LEFT, -1, label.get_theme_font_size(&"font_size")).x
	return ceilf(text_width + label.get_theme_stylebox(&"normal").get_minimum_size().x)


## A size that grows with the editor's text: `lines` text lines of the main font.
static func line_height(control: Control, lines := 1.0) -> float:
	return font(control).get_height(font_size(control)) * lines
