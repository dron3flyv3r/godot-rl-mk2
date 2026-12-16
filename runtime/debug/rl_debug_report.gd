@tool
@abstract
class_name RLDebugReport
extends RLDebugMessage
## A message from the game to the editor. A periodic report (every_msec() above 0) is collected and sent by the game
## link on its own when it is due; any other is sent by the code that has it (a reply to a command, the scene check).


## How often the game link collects and sends this report, in milliseconds of real time; 0: only when sent.
func every_msec() -> int:
	return 0


## Fills the report from the running game; false when there is nothing to send now.
func collect(_link: RLGameLink) -> bool:
	return false
