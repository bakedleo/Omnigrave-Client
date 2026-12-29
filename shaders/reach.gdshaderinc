#ifndef HAS_REACH
#define HAS_REACH
// The place on the table's edge: its light on the band between the cards and the frame, and small things that drift over the rim.
// src/Arena/Reach.cs writes the body from the lights and motes an arena asks for; what they are made of is here.
#include "res://shaders/place.gdshaderinc"
#include "res://shaders/noise.gdshaderinc"

const vec2 CARDS = vec2(7.8, 4.8);
const vec2 CLOTH_EDGE = vec2(8.2, 5.4);

// Light that is laid over a picture the way a painter would, not a lens: as much brighter to the eye on dark cloth as `c` is by itself.
vec3 laid(vec3 c) {
	const float under = .17;
	return pow(pow(max(c, 0.), vec3(.4545)) + under, vec3(2.2)) - pow(under, 2.2);
}

// 0 where cards lie and past the cloth's cut corners, 1 on the band.
float band(vec2 p) {
	vec2 q = abs(p);
	float out_ = max(q.x - CARDS.x, q.y - CARDS.y), past = max(max(q.x - CLOTH_EDGE.x + .03, q.y - CLOTH_EDGE.y + .03), q.x + q.y - CLOTH_EDGE.x - CLOTH_EDGE.y + .5);
	return smoothstep(.03, .35, out_) * step(past, 0.);
}

// Each of these is how strong a light is at `p` (table units), a place `at` it comes from, `r` how far it goes.
float licks(vec2 p, vec2 at, float r) {
	vec2 q = p - at;
	float w = .5 * sin(q.x * 1.3 + arena_time * 1.7) + .35 * sin(q.x * 2.9 - arena_time * 2.6) + .2 * sin(arena_time * 7.3);
	return (1. - smoothstep(.4, r + .35 * w, length(q * vec2(.5, 1.)))) * (.8 + .1 * sin(arena_time * 5.1) + .1 * sin(arena_time * 11.7));
}
float glows(vec2 p, vec2 at, float r) {
	vec2 q = p - at;
	return (1. - smoothstep(.3, r, length(q * vec2(.55, 1.)))) * (.92 + .05 * sin(arena_time * 2.3 + q.x) + .03 * sin(arena_time * 6.1));
}
float rains(vec2 p, vec2 at) {
	vec2 q = p - at;
	q.x += q.y * .8;
	float n = fract(q.x / 1.25), drops = .8 + .2 * sin(q.x * 9. + q.y * 4. + arena_time * 2.2 + 1.5 * sin(q.y * 7. - arena_time));
	return smoothstep(.02, .09, n) * (1. - smoothstep(.91, .98, n)) * (1. - smoothstep(2.9, 3.2, abs(q.x))) * drops;
}
float leads(vec2 p, vec2 at, float r) {
	vec2 q = p - at;
	q.x += q.y * .9;
	vec2 g = abs(fract(vec2(q.x * .8 + q.y * 1.1, q.x * .8 - q.y * 1.1)) - .5);
	return (1. - smoothstep(.43, .5, max(g.x, g.y))) * (1. - smoothstep(r - .5, r, abs(q.x))) * (.93 + .07 * sin(arena_time * .7 + q.x * .4));
}
float shades(vec2 p, vec2 at, float r) {
	vec2 q = p - at, s = vec2(.35 * sin(arena_time * .5), .2 * sin(arena_time * .37));
	return smoothstep(.47, .6, g_noise(p * 1.25 + s) * .6 + g_noise(p * 2.7 - s * 1.6 + 4.) * .4) * (1. - smoothstep(1., r, length(q * vec2(.6, 1.))));
}
float ripples(vec2 p) {
	vec2 s = vec2(arena_time * .16, arena_time * .11);
	float n = abs(g_noise(p * 1.5 + s) - g_noise(p * 1.7 - s + 7.3)), m = abs(g_noise(p * 2.3 - s * 1.3 + 3.) - g_noise(p * 2.1 + s + 11.));
	n = 1. - smoothstep(0., .2, n);
	m = 1. - smoothstep(0., .16, m);
	return n * n + .5 * m * m;
}
float smoulders(vec2 p) {
	float n = g_noise(vec2(p.y * .55 + 7. * step(0., p.x), arena_time * .22)) * .6 + g_noise(vec2(p.y * 1.7, arena_time * .5 + p.x)) * .4;
	return smoothstep(CARDS.x - .2, CLOTH_EDGE.x, abs(p.x) - .25 * n) * (.12 + 1.7 * n * n);
}
float ropes(vec2 p, vec2 at, float r) {
	float s = .55 * sin(arena_time * .55) + .2 * sin(arena_time * .9);
	vec2 l = vec2(p.x * .5 + p.y * .42 + s * .5, p.x * .5 - p.y * .36 + s * .62), g = abs(fract(l) - .5);
	float knot = abs(fract(l.x * 2.) - .5);
	return smoothstep(.02, .055, g.x) * smoothstep(.02, .055, g.y) * (.6 + .4 * smoothstep(.02, .06, knot)) * (1. - smoothstep(r - 2., r, length((p - at) * vec2(.7, 1.))));
}
float passes(vec2 p, float every) {
	float d = p.x - p.y * .5 - fract(arena_time / every) * 30. + 15.;
	return exp(-d * d * .09) + .6 * exp(-(d - 5.5) * (d - 5.5) * 1.6);
}

// Shapes of motes, `u` from -.5 to .5.
float dot_shape(vec2 u, float turn) { return 1. - smoothstep(.1, .5, length(u)); }
float ring_shape(vec2 u, float turn) {
	float l = length(u);
	return (1. - smoothstep(.44, .5, l)) * (.25 + .75 * smoothstep(.3, .45, l)) + 1. - smoothstep(.05, .12, length(u - vec2(-.17, .17)));
}
float star_shape(vec2 u, float turn) {
	float l = length(u);
	return (1. - smoothstep(0., .5, l)) * (1. - smoothstep(0., .09, abs(u.x * u.y) * 9. * l + .02 * l)) + 1. - smoothstep(0., .16, l);
}
float leaf_shape(vec2 u, float turn) {
	float k = cos(turn), e = sin(turn);
	u = vec2(k * u.x + e * u.y, k * u.y - e * u.x);
	u.y /= .3 + .7 * abs(cos(turn * .7 + 1.));
	return (1. - smoothstep(-.02, .02, abs(u.y) - .34 * (1. - 4. * u.x * u.x))) * (.8 + .2 * step(0., u.y));
}
#endif
