@tool
extends MenuButton
## The "⋯" menu at the end of a row of actions or of a card's header: the editor's menu icon (its text "⋯" where the
## theme has no such icon), "More actions" as its tooltip. The owner fills its popup. Preloaded, no class_name.

const RLTheme := preload("res://addons/godot_rl/editor/ui/rl_theme.gd")

const ICON := &"GuiTabMenuHl"
const FALLBACK_TEXT := "⋯"
const TOOLTIP := "More actions"


func _init(tooltip := TOOLTIP) -> void:
	tooltip_text = tooltip
	flat = false
	text = FALLBACK_TEXT


func _notification(what: int) -> void:
	if what == NOTIFICATION_THEME_CHANGED:
		icon = RLTheme.icon_or_null(self, ICON)
		text = "" if icon != null else FALLBACK_TEXT
