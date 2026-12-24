@tool
extends VBoxContainer
## The frame every host puts a card in (RLCard: an Overview card, a Workers card, a model's Details card): a header with
## the card's heading(), icon and hint() over the card's body. show_subject() shows the frame only while the card is
## relevant to the subject and hands it the subject; the heading and the hint are read again after, for a card whose
## header follows what it shows; without a heading there is no header. Preloaded, no class_name.

const RLSectionHeader := preload("res://addons/godot_rl/editor/ui/section_header.gd")

var card: RLCard
var header: RLSectionHeader
var body: Control


func _init(card_: RLCard, context: RLEditorContext) -> void:
	card = card_
	size_flags_horizontal = Control.SIZE_EXPAND_FILL
	header = RLSectionHeader.new(card.heading())
	header.icon_name = card.icon_name()
	header.hint = card.hint()
	add_child(header)
	body = card.build_body(context)
	body.size_flags_vertical = Control.SIZE_EXPAND_FILL
	add_child(body)


## Shows the frame while the card is relevant to `subject` and hands it the subject; hides it otherwise. Returns
## whether it shows.
func show_subject(subject: Variant) -> bool:
	visible = subject != null and card.is_relevant(subject)
	if visible:
		card.show(subject)
		header.title = card.heading()
		header.visible = not header.title.is_empty()
		header.hint = card.hint()
	return visible
