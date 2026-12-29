// The cloth of Pearlwater lies under clear water: rings run out from a card that lands, coral sways, and light travels along the pearls.
#include "res://shaders/place.gdshaderinc"
#include "res://shaders/noise.gdshaderinc"
#include "res://shaders/stirs.gdshaderinc"
#define BENDS

// 1 on an upright phone, where names of zones lie on the border: it steps back there.
uniform float quiet = 0.;

const vec2 CLOTH_EDGE = vec2(8.2, 5.4);

// 0 where cards lie, 1 on the border.
float border(vec2 p) {
	vec2 q = abs(p) - vec2(7.6, 4.8);
	return smoothstep(-.2, .25, max(q.x, q.y));
}

// How much of a corner's coral is here: it sways, the pearls and lines beside it do not.
float corner(vec2 p) {
	vec2 q = (vec2(7.72, 4.86) - abs(p)) / vec2(2.9, 2.5);
	return q.x < 0. || q.y < 0. ? 0. : (1. - smoothstep(.35, 1., q.x + q.y)) * smoothstep(0., .12, min(q.x, q.y));
}

vec2 bend(vec2 p) {
	vec2 b = stirred(p, 2.7, 7.).xy * .06;
	float c = corner(p);
	if (c > 0.) b += c * .05 * vec2(sin(arena_time * 1.1 + p.y * 1.7) + .5 * sin(arena_time * 1.9 + p.x * 2.3), .6 * cos(arena_time * .9 + p.x * 1.9));
	return vec2(b.x, -b.y) / (CLOTH_EDGE * 2.);
}

void surface(vec3 at, vec3 n, vec2 uv, inout vec3 base, inout vec3 glow, inout float rough) {
	if (abs(n.z) < .5) return;
	vec2 p = at.xy;
	float rim = border(p), t = arena_time;
	base *= 1. - quiet * .72 * smoothstep(4.0, 4.75, abs(p.y));
	vec3 stir = stirred(p, 2.7, 9.);
	glow += vec3(.03, .19, .2) * stir.z * .5;
	if (rim <= 0.) return;
	// A slow light goes round, and each pearl and shell it meets answers in its own colour of nacre.
	float light = smoothstep(.12, .6, dot(base, vec3(.3, .55, .15))), way = atan(p.y / 5.4, p.x / 8.2);
	float pass = pow(.5 + .5 * cos(way * 2. - t * .5), 6.), own = g_hash(floor(p * 4.5));
	vec3 nacre = .5 + .5 * cos(vec3(0., 2.1, 4.2) + way * 9. + t * .6 + own * 2.);
	glow += (vec3(.16, .3, .3) + .22 * nacre) * light * rim * (pass + .25 * pow(.5 + .5 * sin(t * (1. + own) + own * 40.), 8.)) * (1. - .9 * quiet);
}
