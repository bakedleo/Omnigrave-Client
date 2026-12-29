// Corsair's cloth is a sea chart that lives a little: its ships rock, its serpents dive and rise, the gold of the border catches the sun, and a card that lands sends a line of gold outward.
#include "res://shaders/place.gdshaderinc"
#include "res://shaders/noise.gdshaderinc"
#include "res://shaders/stirs.gdshaderinc"
#define BENDS

const vec2 CLOTH_EDGE = vec2(8.2, 5.4);

float about(vec2 d, vec2 wide) {
	d /= wide;
	return 1. - smoothstep(.55, 1., length(d));
}

// A ship at `c` turns about its keel, by a small angle.
vec2 rocks(vec2 p, vec2 c, float phase) {
	vec2 d = p - c;
	float k = about(d, vec2(.3, .36));
	if (k <= 0.) return vec2(0.);
	return k * (vec2(-d.y, d.x) * .22 * sin(arena_time * 1.3 + phase) + vec2(.03 * sin(arena_time * .5 + phase), .02 * sin(arena_time * 1.7 + phase)));
}

// A serpent: a wave runs along its back.
vec2 dives(vec2 p, vec2 c, float phase) {
	vec2 d = p - c;
	float k = about(d, vec2(1.05, .5));
	return k <= 0. ? vec2(0.) : vec2(0., k * .055 * sin(d.x * 4.2 + arena_time * 1.8 + phase));
}

vec2 bend(vec2 p) {
	vec2 b = stirred(p, 3.1, 14.).xy * .02;
	// Only along the border are drawings.
	if (abs(p.y) > 4.) b += rocks(p, vec2(-1.81, 4.64), 0.) + rocks(p, vec2(1.79, -4.61), 2.) + dives(p, vec2(4.3, 4.56), 0.) + dives(p, vec2(-4.25, -4.56), 3.);
	else if (abs(p.x) > 6.9) b += rocks(p, vec2(-7.43, 1.64), 4.) + rocks(p, vec2(7.43, -1.62), 1.);
	return vec2(b.x, -b.y) / (CLOTH_EDGE * 2.);
}

void surface(vec3 at, vec3 n, vec2 uv, inout vec3 base, inout vec3 glow, inout float rough) {
	if (abs(n.z) < .5) return;
	vec2 p = at.xy, q = abs(p) - vec2(6.9, 4.1);
	glow += vec3(.24, .135, .04) * stirred(p, 3.1, 60.).z * .55;
	float rim = smoothstep(0., .5, max(q.x, q.y));
	if (rim <= 0.) return;
	// Sails and clouds let the sun through in turns: it wanders over the gold.
	float gold = smoothstep(.1, .42, base.r) * smoothstep(.03, .16, base.r - base.b), t = arena_time;
	float sweep = fract((p.x + p.y * .6) * .045 - t * .055), gleam = smoothstep(.0, .06, sweep) * smoothstep(.16, .06, sweep);
	float grain = .55 + .75 * g_noise(p * 19.);
	glow += vec3(.62, .4, .14) * gold * rim * gleam * grain * .75;
}
