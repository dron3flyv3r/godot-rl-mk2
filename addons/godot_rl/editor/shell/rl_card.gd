@tool
@abstract
class_name RLCard
extends RLEditorView
## A titled card of a view: an Overview card of a run (RLRunCard), a card of a run's Workers tab (RLWorkersCard), a
## card of a model's Details (RLModelCard). The host frames it (CardFrame: a header with its heading(), icon and hint()
## over its body), shows it only while is_relevant(subject) and calls show(subject) when the subject changed. The body is
## made once; show() changes only its values. Each kind names its subject's type in its own overrides.


# docs: hook
## The text of the card's header; the title by default.
func heading() -> String:
	return title()


# docs: hook
## Dim text at the right end of the header ("must match the agent"); empty for none.
func hint() -> String:
	return ""


## The card's body, under its header; made once.
@abstract func build_body(context: RLEditorContext) -> Control


# docs: hook
## False while the card has nothing to say about `subject`: the host hides it.
func is_relevant(_subject) -> bool:
	return true


## Shows `subject` in the body.
@abstract func show(subject) -> void
