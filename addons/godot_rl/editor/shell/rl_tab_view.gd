@tool
@abstract
class_name RLTabView
extends RLEditorView
## A view a tab host (ViewTabs) shows one at a time: a page of the GodotRL screen, a tab of the run view, a tab of the
## model view. The host hands the tab its subject (the chosen run, the chosen model; none for a page): it lists the tab
## only while is_relevant(subject), and calls show(subject) when the subject changed and the tab is on screen or comes
## on screen. focus(target) asks the tab to bring one thing of its subject forward (a metric, a model) when something
## opens it at that. While its host is on screen the tab on screen is told shown(), polled and told hidden() when it
## leaves. Each kind (RLScreenPage, RLRunTab, RLModelTab) names its subject's type in its own overrides.


## False while the tab has nothing to show for `subject`: the host hides it.
func is_relevant(_subject) -> bool:
	return true


## Shows `subject` (the host calls it when the subject changed and the tab is on screen or comes on screen).
func show(_subject) -> void:
	pass


## Brings `target` forward, a thing of the subject the tab shows (a metric, a model, ...); nothing by default.
func focus(_target) -> void:
	pass


## The tab is on screen: read what changed since (about once a second).
func poll() -> void:
	pass


## The tab came on screen.
func shown() -> void:
	pass


## The tab left the screen.
func hidden() -> void:
	pass
