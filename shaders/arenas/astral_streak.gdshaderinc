// Light that moves out there. COMET: a head and two tails, away from the sun. METEOR: what burns up over the planet, INSTANCE_CUSTOM its number.
// TRAIL: the long glow behind a shuttle, along its own -x.
#include "res://shaders/arenas/astral_far.gdshaderinc"
uniform vec3 place = vec3(0., 1., 0.);
uniform mat3 axes;
uniform vec3 globe_at = vec3(0., 0., -1.);
uniform float there = 1.;
varying vec2 on;
varying float full;

void vertex() {
	on = UV;
	full = 1.;
	vec3 w;
#ifdef COMET
	vec3 back = normalize(place * dot(place, sun) - sun), side = cross(place, back);
	w = turn * (place + back * (on.x - .04) * .62 + side * (on.y - .5) * .30);
#endif
#ifdef METEOR
	float n = INSTANCE_CUSTOM.x, beat = arena_time / (5. + 3.7 * g_hash(vec2(n, 1.))) + n * .37, i = floor(beat), f = fract(beat) * 5.;
	vec3 u = normalize(cross(globe_at, vec3(0., 0., 1.))), v = cross(globe_at, u);
	float a = g_hash(vec2(i, n)) * TAU, r = .30 + .26 * g_hash(vec2(n, i + 5.)), b = g_hash(vec2(i + 9., n)) * TAU;
	vec3 home = normalize(globe_at + (u * cos(a) + v * sin(a)) * r * .9), go = normalize(u * cos(b) + v * sin(b)), side = cross(home, go);
	full = smoothstep(0., .2, f) * smoothstep(1.4, .5, f);
	w = turn * (home + go * (on.x * .05 + f * .035) + side * (on.y - .5) * .0045);
#endif
#ifdef TRAIL
	w = place + axes * VERTEX;
	full = there;
#endif
	vec4 p = PROJECTION_MATRIX * vec4(mat3(VIEW_MATRIX) * to_godot(w), 1.);
	p.z = p.w * 1e-7;
	POSITION = full > .001 ? p : vec4(0., 0., -1., 1.);
}

void fragment() {
	float v = on.y * 2. - 1.;
	vec3 c = vec3(0.);
#ifdef COMET
	float x = max(0., on.x - .04) / .96, wave = g_noise(vec2(x * 7. - arena_time * .35, 3.)) - .5;
	float ion = exp(-abs(v + wave * .10 * x) / (.012 + .07 * x)) * exp(-x * 2.6), fan = exp(-pow((v - .55 * x * x - .1 * x) / (.03 + .34 * x), 2.)) * exp(-x * 3.4) * (.7 + .6 * g_noise(vec2(x * 9. - arena_time * .2, v / (.1 + x) * 3.)));
	c = vec3(.30, .62, 1.) * ion * .8 + vec3(1., .86, .66) * fan * .55;
	c *= smoothstep(-.02, .02, on.x - .035);
	float r = length(vec2((on.x - .04) * .62, (on.y - .5) * .30));
	c += vec3(.75, 1., .92) * (exp(-r * 260.) * 1.6 + exp(-r * 60.) * .35);
#endif
#ifdef METEOR
	c = mix(vec3(1., .45, .12), vec3(1., .95, .8), on.x * on.x) * pow(on.x, 2.5) * (1. - smoothstep(.1, 1., abs(v) / max(.05, on.x))) * full * 1.6;
#endif
#ifdef TRAIL
	c = vec3(.25, .60, 1.) * exp(-v * v * 7.) * pow(on.x, 2.2) * (.85 + .15 * sin(arena_time * 31.)) * full;
	c += vec3(.8, .95, 1.) * exp(-v * v * 60.) * pow(on.x, 7.) * full;
#endif
	ALBEDO = seen(c);
}
