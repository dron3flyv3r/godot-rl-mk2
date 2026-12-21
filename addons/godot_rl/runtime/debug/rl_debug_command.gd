@tool
@abstract
class_name RLDebugCommand
extends RLDebugMessage
## A message from the editor to the game: the game link decodes it and calls apply().


## Carries the command out in the running game.
@abstract func apply(link: RLGameLink) -> void
