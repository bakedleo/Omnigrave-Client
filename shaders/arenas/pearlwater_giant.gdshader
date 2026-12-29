shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled, fog_disabled;
// The great swimmers, that bend as they go: KIND 0 a humpback whale, 1 a manta ray, 2 a turtle. The nose is at +x, one unit is their length.
#include "res://shaders/arenas/pearlwater_sea.gdshaderinc"
uniform int kind = 0;
uniform vec3 top = vec3(.05, .16, .29);
uniform vec3 belly = vec3(.56, .72, .72);
uniform float phase = 0.;
uniform float net_scale = 9.;
varying vec3 p;
varying vec3 n;

float spots(vec2 q, float r) {
	vec2 i = floor(q), f = fract(q) - .5, o = fract(sin(vec2(dot(i, vec2(12.7, 31.1)), dot(i, vec2(26.9, 18.3)))) * 437.5);
	return step(length(f - (o - .5) * .6), r * o.x);
}

void vertex() {
	p = VERTEX;
	float u = .5 - p.x, t = arena_time + phase, s = abs(p.y);
	vec3 q = p;
	if (kind == 0) {
		float a = t * .55 - u * 2.6;
		q.z += .085 * u * u * sin(a);
		// The arms row a little.
		q.z += .22 * max(0., s - .12) * sin(t * .4 + 1.);
	} else if (kind == 1) {
		q.z += .42 * s * sin(t * 1.1 - s * 2.5);
		q.y *= 1. - .12 * s * (.5 + .5 * cos(t * 1.1 - 1.4));
	} else if (UV.x > .5) {
		// The front flippers fly, the hind ones steer.
		float o = max(0., s - .2), front = step(0., p.x);
		q.z += o * mix(.35 * sin(t * 1.3 - 1.), .62 * sin(t * 1.3 - o * 2.4) - .12, front);
		q.x -= o * front * .35 * cos(t * 1.3 - o * 2.);
	}
	VERTEX = q;
	n = to_arena(normalize(MODEL_NORMAL_MATRIX * NORMAL));
}

void fragment() {
	vec3 a = top, b = belly, c = a, m = normalize(n);
	float s = abs(p.y), j = .012 * sin(p.x * 46.) + .006 * sin(p.x * 103. + s * 30.), below = step(m.z, 0.);
	if (kind == 0) {
		float edge = -.035 + j + .05 * smoothstep(.1, -.4, p.x);
		if (p.z < edge && s < .13) { c = b; if (p.x > -.02 && fract(p.y * 52.) < .2) c = mix(a, b, .45); }
		if (s > .13 && p.x > -.35) { c = mix(a, b, below); if (p.x > .13) c = mix(c, b, .6); }
		if (p.x < -.45 && s > .03) c = mix(c, b, below);
		c = mix(c, b, .75 * spots(vec2(p.x * 34., atan(p.z, s) * 5.), .2) * step(.24, p.x) * step(edge, p.z));
		vec2 q = vec2(p.x - .235, p.z + .008);
		if (length(q) < .0125 && s > .05) c = vec3(.002, .003, .006);
		if (length(q - vec2(.004, .004)) < .004 && s > .05) c = vec3(1.);
	} else if (kind == 1) {
		if (p.z < -.004) {
			c = b;
			if (s > .5 || p.x < .02 - .42 * s + j - .1) c = mix(a, b, .35);
			if (s < .1 && s > .03 && p.x > .02 && p.x < .17 && fract(p.x * 30.) < .3) c = a;
		} else {
			float v = abs(p.x - .13 + .5 * s);
			if (v < .055 * smoothstep(.05, .13, s) * smoothstep(.34, .16, s) + j * .6) c = b;
			c = mix(c, b, .8 * spots(p.xy * 22., .17) * step(p.x, .06));
		}
		if (length(p - vec3(.235, sign(p.y) * .1, .006)) < .017) c = vec3(.002, .003, .006);
	} else {
		// Shields on the shell, scales on the skin.
		if (UV.x < .5) {
			vec2 g = vec2(p.x * 4.2, p.y * 4.6);
			float row = floor(g.x + .5), k = min(abs(fract(g.x + .5) - .5) * 2., 1.), mid = step(s, .12);
			float line = min(min(abs(s - .12) * 9., mid > .5 ? 1. - k : 1. - abs(fract(g.x) - .5) * 2.), (.34 - length(p.xy * vec2(.78, 1.))) * 6.);
			c = mix(a, a * 1.7 + vec3(.05, .04, 0.), smoothstep(.12, .16, line));
			c = mix(a * .45, c, smoothstep(.03, .07, line));
			if (p.z < -.02) c = b;
		} else {
			c = mix(b * .8, a * .8, smoothstep(.14, .2, t_cells(p.xy * 34.).x * .8 + .05));
			c = mix(c, b, below * .7);
			if (length(vec2(p.x - .5, p.z - .035)) < .014) c = vec3(.002, .003, .006);
		}
	}
	ALBEDO = sunk(c, m, vec3(0.), -VERTEX.z, t_net(p.xy * net_scale + 3.));
}
