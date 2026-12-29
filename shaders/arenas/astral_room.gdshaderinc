#ifndef ASTRAL_ROOM
#define ASTRAL_ROOM
// The room of Astral Meridian as light sees it: a box with openings. How much of a ray from `p` along `s` gets out of a window.
#include "res://shaders/place.gdshaderinc"
#include "res://shaders/noise.gdshaderinc"
uniform vec3 sun = vec3(0., 0., 1.);
uniform vec3 planet = vec3(-.13, .87, -.48);
uniform vec3 seat_eye = vec3(0., -13.5, 6.6);

// Inside a frame from a to b, with an edge as soft as w.
float pane(vec2 q, vec2 a, vec2 b, float w) {
	vec2 k = smoothstep(a - w, a + w, q) * (1. - smoothstep(b - w, b + w, q));
	return k.x * k.y;
}
float bar(float x, float half_, float w) { return smoothstep(half_ - w, half_ + w, abs(x)); }

float outside(vec3 p, vec3 s, float blur) {
	vec3 k = 1. / (abs(s) + 1e-4);
	float side = (31. - p.x * sign(s.x)) * k.x, end = s.y > 0. ? (31. - p.y) * k.y : (34. + p.y) * k.y, up = s.z > 0. ? (17. - p.z) * k.z : 1e4, t = min(side, min(end, up));
	if (t < .05) return 0.;
	vec3 h = p + s * t;
	float w = .05 + blur * t, o;
	if (t == up) o = pane(h.xy, vec2(-9.4, -15.6), vec2(9.4, 10.8), w) * bar(h.y + 2.5, 1.4, w);
	else if (t == side) {
		o = pane(h.yz, vec2(15.4, 1.5), vec2(27.6, 12.6), w);
		o += s.x < 0. ? pane(h.yz, vec2(-15.4, 1.5), vec2(9.2, 9.1), w) * bar(h.y + 7., .4, w) * bar(h.y - 1.6, .4, w) : pane(h.yz, vec2(-15.6, 1.7), vec2(2.2, 12.6), w) * bar(h.y + 6.7, .4, w);
	}
	else if (s.y > 0.) o = pane(h.xz, vec2(-23., -5.), vec2(23., 13.2), w) * bar(abs(h.x) - 7.6, .62, w);
	else o = pane(vec2(abs(h.x), h.z), vec2(9.6, 1.9), vec2(28., 12.6), w) * bar(abs(h.x) - 18.8, .4, w);
	return o;
}

// The sun itself: the table keeps some of it off the floor.
vec3 sunshine(vec3 p, vec3 n) {
	float c = dot(n, sun);
	if (c <= 0.) return vec3(0.);
	float o = outside(p, sun, .006), t = (-.6 - p.z) / max(sun.z, .001);
	if (o <= 0.) return vec3(0.);
	if (t > 0.) {
		vec2 q = abs(p.xy + sun.xy * t) - vec2(9.1, 6.9);
		o *= smoothstep(-.1, .1 + .012 * t, max(q.x, q.y));
	}
	return vec3(1., .85, .64) * 1.2 * o * c;
}

// What the sky looks like from the room in one direction, roughly: enough for a polished floor.
vec3 skylight(vec3 r) {
	float a = acos(clamp(dot(r, planet), -1., 1.)), day = smoothstep(-.5, .6, dot(normalize(r - planet * dot(r, planet) + 1e-4), sun));
	return mix(vec3(.012, .018, .04), vec3(.10, .23, .42) * (.25 + .75 * day), 1. - smoothstep(.55, .62, a)) + vec3(.35, .65, 1.) * exp(-abs(a - .6) * 26.) * day * .7;
}
#endif
