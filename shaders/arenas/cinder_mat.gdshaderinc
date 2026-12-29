// The ground the cards lie on is a slab of basalt over fire: quiet plates in the middle, and round them cracks that open and close and show how deep it is.
#include "res://shaders/place.gdshaderinc"
#include "res://shaders/noise.gdshaderinc"
#include "res://shaders/stirs.gdshaderinc"

vec2 h_two(vec2 p) {
	vec3 q = fract(p.xyx * vec3(.1031, .1030, .0973));
	q += dot(q, q.yzx + 33.33);
	return fract((q.xx + q.yz) * q.zy);
}

// Plates of broken stone: how wide the seam to the next one is, and the plate's own number.
vec2 plates(vec2 p) {
	vec2 v = p * 1.39;
	v += .19 * g_noise(v * 2.6) + .071 * g_noise(v * 6.);
	vec2 id = floor(v), f = fract(v);
	float first = 10., second = 10., tone = 0.;
	for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++) {
		vec2 off = vec2(float(i), float(j)), seed = h_two(id + off), d = off + .12 + .76 * seed - f;
		float l = dot(d, d);
		if (l < first) { second = first; first = l; tone = seed.x; } else second = min(second, l);
	}
	return vec2(sqrt(second) - sqrt(first), tone);
}

void surface(vec3 at, vec3 n, vec2 uv, inout vec3 base, inout vec3 glow, inout float rough) {
	if (abs(n.z) < .5) return;
	float t = arena_time;
	vec2 p = at.xy, q = abs(p) - vec2(7.45, 4.65);
	float free = smoothstep(0., .32, max(q.x, q.y) + .105 * sin(p.x * 3.5 + p.y * 2.1) + .061 * cos(p.y * 8. - p.x * 5.));
	vec3 stir = stirred(p, 2.6, 26.);
	vec2 top = plates(p);
	float grit = g_noise(p * 8.3);
	// Heat wanders along under the stone, and rises where something struck it.
	float heat = smoothstep(.28, .78, g_noise(p * .69 + vec2(t * .29, t * .11)) + .12 * sin(p.y * 2.8 + t)), open = free * heat, hit = stir.z * (1. - smoothstep(0., .09, top.x));
	float cut = 1. - smoothstep(0., .038 + .1 * open, top.x);
	base *= .77 + .31 * top.y + .15 * grit - cut * (.12 + .6 * free);
	// A ring of light runs out through the seams, also below the cards.
	glow += hit * vec3(1.1, .16, .02) * (.35 + .65 * free);
	if (free <= 0.) return;
	// Down in the crack: the same seams, seen further along the eye's way, hotter the deeper they are.
	vec2 slide = -sight.xy / max(.35 * length(sight), sight.z);
#ifdef LOW
	float low = top.x, deep = top.x;
#else
	float low = plates(p + slide * .03).x, deep = plates(p + slide * .06).x;
#endif
	float wide = .012 + .115 * heat, run = g_noise(p * 3.1 + vec2(t * .5, -t * .37)), breath = .82 + .18 * sin(t * 1.3 + p.x * .9 + p.y * 1.7);
	float hot = smoothstep(wide * 1.25, wide * .5, low), core = smoothstep(wide * .8, wide * .1, deep) * smoothstep(.3, .62, run);
	vec3 fire = vec3(.95, .085, .006) * hot + vec3(1.25, .56, .11) * core * hot;
	// It lights the walls of its crack, and the stone about it.
	fire *= .25 + .75 * cut;
	fire += vec3(.42, .03, .003) * exp(-top.x * 7.) * (.75 + .5 * grit);
	glow += fire * open * breath * 1.15;
	// Glints of ore in the stone.
	glow += vec3(.5, .16, .03) * step(.985, g_hash(floor(p * 34.))) * free * (.5 + .5 * sin(t * 2. + g_hash(floor(p * 34.) + 3.) * 40.)) * .4 * (1. - cut);
}
