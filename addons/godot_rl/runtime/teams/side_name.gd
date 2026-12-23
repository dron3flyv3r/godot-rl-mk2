extends RefCounted
## What a side of a match is called for a person: its path below the environment ("Red", "Seeker/Agent"), since the agent
## nodes of a game often share one name. Preloaded, no class_name.


static func of(side: Node, environment: Node) -> String:
	return String(environment.get_path_to(side))
