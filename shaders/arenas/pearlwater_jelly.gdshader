shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, shadows_disabled, fog_disabled, depth_draw_opaque;
// Jellyfish: the bell closes and drives them up, then they sink. A light runs down their arms with every beat.
// Each instance: its place and size, its colour, INSTANCE_CUSTOM a phase and one over its size.
#include "res://shaders/arenas/pearlwater_sea.gdshaderinc"
uniform float arms = 0.;
varying vec3 own;
varying vec3 n;
varying float beat;
varying vec3 dye;

void vertex() {
	float q = INSTANCE_CUSTOM.x, t = arena_time, b = t * 1.5 + q;
	vec3 p = VERTEX;
	own = p;
	dye = COLOR.rgb;
	float squeeze = pow(.5 + .5 * sin(b), 2.);
	p.xy *= 1. - .2 * squeeze * smoothstep(.6, -.2, p.z) + .06;
	p.z *= 1. + .12 * squeeze;
	float hang = max(0., -p.z - .1);
	p.xy += hang * .2 * vec2(sin(b * .87 + p.z * 2.4), cos(b * .73 + p.z * 2.));
	p.z -= hang * .12 * squeeze;
	vec3 lean = vec3(.16 * sin(t * .4 + q), .16 * cos(t * .33 + q), 0.);
	p.xy += lean.xy * p.z;
	p += vec3(3. * sin(t * .13 + q), 3. * cos(t * .11 + q * 2.), 2.4 * sin(t * .21 + q * 1.7) + .35 * sin(b - .9)) * INSTANCE_CUSTOM.y;
	VERTEX = p;
	n = to_arena(normalize(MODEL_NORMAL_MATRIX * NORMAL));
	beat = b;
}

void fragment() {
	vec3 v = normalize(to_arena(mat3(INV_VIEW_MATRIX) * VIEW)), m = normalize(n);
	float edge = 1. - abs(dot(m, v)), r = length(own.xy), an = atan(own.y, own.x);
	vec3 c = dye * mix(.62, 1.05, smoothstep(-.1, .3, dot(m, SUN)));
	float a;
	if (arms > .5) {
		float pulse = smoothstep(.75, 1., sin(beat + own.z * 2.2));
		a = .62 * smoothstep(-2.8, -1.2, own.z) + .18;
		c += (dye * .7 + .15) * pulse;
	} else {
		a = mix(.5, .92, smoothstep(.35, .8, edge));
		// Four pale rings in the bell and a seam of beads along its rim.
		c = mix(c, dye * .4 + .55, smoothstep(.3, .22, abs(length(vec2((fract(an * .6366 + .5) - .5) * 1.1, r - .42)) - .17) * 6.));
		c += (dye * .5 + .3) * step(.86, r) * step(.6, fract(an * 3.82)) * (.6 + .4 * sin(beat));
		c += dye * .25 * smoothstep(.5, .9, edge);
	}
	ALBEDO = mix(c, sea_haze, smoothstep(sea_way.x, sea_way.y, -VERTEX.z));
	ALPHA = a;
}
