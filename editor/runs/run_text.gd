@tool
extends RefCounted
## How the Runs page words a run's numbers: steps with thousands separators ("152,000"), a duration ("1 m 35 s"), a
## local date and time, a byte size. Preloaded, no class_name.

const SECONDS_PER_MINUTE := 60
const SECONDS_PER_HOUR := 3600
const KILOBYTE := 1024
const MEGABYTE := 1024 * 1024
const DATE_TIME_LENGTH := 16
const ISO_SECONDS_LENGTH := 19


## 152000 -> "152,000".
static func count(value: int) -> String:
	var digits := str(absi(value))
	var grouped := ""
	for i in digits.length():
		if i > 0 and (digits.length() - i) % 3 == 0:
			grouped += ","
		grouped += digits[i]
	return ("-" if value < 0 else "") + grouped


## 95 -> "1 m 35 s", 3700 -> "1 h 01 m", 12 -> "12 s".
static func duration(seconds: float) -> String:
	var whole := int(roundf(seconds))
	if whole < SECONDS_PER_MINUTE:
		return "%d s" % whole
	if whole < SECONDS_PER_HOUR:
		@warning_ignore("integer_division")
		return "%d m %02d s" % [whole / SECONDS_PER_MINUTE, whole % SECONDS_PER_MINUTE]
	@warning_ignore("integer_division")
	return "%d h %02d m" % [whole / SECONDS_PER_HOUR, whole % SECONDS_PER_HOUR / SECONDS_PER_MINUTE]


## An ISO 8601 UTC time as the user's local "2026-12-16 11:08"; empty when it is empty or cannot be read.
static func local_time(iso_utc: String) -> String:
	if iso_utc.length() < ISO_SECONDS_LENGTH:
		return ""
	var unix := Time.get_unix_time_from_datetime_string(iso_utc.left(ISO_SECONDS_LENGTH))
	var offset_minutes: int = Time.get_time_zone_from_system()["bias"]
	return Time.get_datetime_string_from_unix_time(int(unix) + offset_minutes * SECONDS_PER_MINUTE, true).left(DATE_TIME_LENGTH)


## 18432 -> "18 KB".
static func size(bytes: int) -> String:
	if bytes >= MEGABYTE:
		return "%.1f MB" % (float(bytes) / MEGABYTE)
	return "%d KB" % maxi(1, int(roundf(float(bytes) / KILOBYTE)))



## A metric group's name ("Episode", "Learning") from its enum value.
static func group_label(group: RLMetric.MetricGroup) -> String:
	return String(RLMetric.MetricGroup.find_key(group)).capitalize()
