@tool
extends RefCounted
## How long ago something happened, in the words the Inspector uses ("2 min ago"). Preloaded, no class_name.

const MINUTE := 60
const HOUR := 3600
const DAY := 86400


static func of(seconds: int) -> String:
	if seconds < MINUTE:
		return "just now"
	if seconds < HOUR:
		@warning_ignore("integer_division")
		return "%d min ago" % (seconds / MINUTE)
	if seconds < DAY:
		@warning_ignore("integer_division")
		return "%d h ago" % (seconds / HOUR)
	@warning_ignore("integer_division")
	return "%d d ago" % (seconds / DAY)
