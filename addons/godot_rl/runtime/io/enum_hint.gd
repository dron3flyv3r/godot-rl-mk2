extends RefCounted
## The members of a typed enum variable, read from its property hint ("Stay:0,Left:4"). Preloaded, no class_name.


class RLMembers:
	extends RefCounted
	## The member names in snake_case.
	var labels := PackedStringArray()
	var values := PackedInt64Array()


static func parse(hint: String) -> RLMembers:
	var members := RLMembers.new()
	for entry in hint.split(",", false):
		var parts := entry.strip_edges().split(":")
		members.labels.append(parts[0].to_snake_case())
		members.values.append(int(parts[1]) if parts.size() > 1 else members.values.size())
	return members
