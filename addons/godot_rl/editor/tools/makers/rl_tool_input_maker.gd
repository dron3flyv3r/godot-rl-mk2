@tool
@abstract
class_name RLToolInputMaker
extends RefCounted
## Makes something a tool can work on, for an input that has nothing to offer yet or needs another: a recording of a game, a data set,
## a set of saved agents. To add one, write one class_name script that extends this; the Tools tab finds it by its class and puts its
## button beside the input's picker, and beside the reason of a tool that cannot open without the input.


## The id of the input kind it makes things for (ToolInputKind.Id in C#: "recording").
@abstract func input_kind() -> StringName


## The button's text. End it in "…" when it opens a dialog.
@abstract func button_text() -> String


# docs: hook
## What the button's tooltip says.
func tooltip() -> String:
	return ""


## The user pressed the button. Ask what is needed in a dialog of your own (context.host_dialog()), start the work and call
## `begun` with its RLToolInputMaking, which the page follows. Call nothing when the user changes their mind.
@abstract func open(context: RLEditorContext, asked: RLToolInputAsk, begun: Callable) -> void


# docs: hook
## The file (an absolute path) behind the candidate `key`, so the page can show it in the file manager and delete it. Empty: there is
## none, and the page offers neither.
func file_of(_asked: RLToolInputAsk, _key: String) -> String:
	return ""
