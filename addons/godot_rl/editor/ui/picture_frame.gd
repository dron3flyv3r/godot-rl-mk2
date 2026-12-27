@tool
extends Control
## One picture, as wide as its place but not taller than MOST_LINES, in its own proportions. The tooltip names the value under the
## mouse. Preloaded, no class_name.

const RLPixelPicture := preload("res://addons/godot_rl/editor/ui/pixel_picture.gd")
const NumberText := preload("res://addons/godot_rl/editor/ui/number_text.gd")
const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

## In text lines.
const MOST_LINES := 18.0
const LEAST_WIDTH_LINES := 4.0
const VALUE := "Row %d, column %d: %s"

var picture: RLPixelPicture


func _init() -> void:
	mouse_filter = Control.MOUSE_FILTER_PASS
	texture_filter = CanvasItem.TEXTURE_FILTER_NEAREST


## The same picture again keeps its texture.
func show_picture(next: RLPixelPicture) -> void:
	if picture == null or not picture.looks_like(next):
		picture = next
		update_minimum_size()
		queue_redraw()


## Where the picture is drawn.
func picture_rect() -> Rect2:
	return Rect2(Vector2.ZERO, picture.fitted(Vector2(maxf(size.x, 1.0), RLTheme.line_height(self, MOST_LINES))))


func _get_minimum_size() -> Vector2:
	return Vector2(RLTheme.line_height(self, LEAST_WIDTH_LINES), picture_rect().size.y if picture != null else 0.0)


func _get_tooltip(at: Vector2) -> String:
	if picture == null or not picture.has_values() or not picture_rect().has_point(at):
		return ""
	var cell := Vector2i((at / picture_rect().size * Vector2(picture.size)).floor())
	return VALUE % [cell.y, cell.x, NumberText.short(picture.value_at(at, picture_rect()))]


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED and picture != null:
		picture.forget_colors()
	if what == NOTIFICATION_THEME_CHANGED or what == NOTIFICATION_RESIZED:
		update_minimum_size()
		queue_redraw()


func _draw() -> void:
	if picture != null:
		picture.draw(self, picture_rect())
