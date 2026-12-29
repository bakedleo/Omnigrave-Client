// A card that breaks: the splinters keep their part of the picture, their edges glow, and they fly from where it was struck.
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;
#include "common.gdshaderinc"
uniform sampler2D front : source_color, filter_linear_mipmap, hint_default_black;
uniform sampler2D back : source_color, filter_linear_mipmap, hint_default_black;
uniform float up = 1.; // 1: its picture lay up
uniform float birth = 0.;
uniform float life = 1.;
uniform float chance = 0.;
uniform vec2 struck = vec2(0.); // in parts of the card
uniform vec3 push = vec3(0.);
uniform vec3 ink = vec3(1., .5, .2);
varying flat float u;

void vertex() {
	// COLOR.rg: the middle of the splinter, b: chance. UV2.x: 1 at its rim, 0 in its middle.
	float t = max(0., now - birth);
	u = clamp(t / life, 0., 1.);
	vec2 m = COLOR.rg * 2. - 1.;
	float k = fract(COLOR.b * 7.31 + chance), k2 = fract(COLOR.b * 17.7 + chance * 3.), e = (1. - exp(-t * 3.2)) / 3.2;
	vec2 away = m - struck; float d = length(away) + .05;
	vec3 v = vec3(away / d * (1.1 + 1.7 * k) / (.5 + d), 1.2 + 2.4 * k2) + push;
	vec3 axis = normalize(vec3(k - .5, k2 - .5, k * k2 - .2) + .001);
	float turn = t * (3. + 9. * k) * step(.0, t), c = cos(turn), s = sin(turn);
	vec3 q = (VERTEX - vec3(m, 0.)) * (1. - .55 * u);
	q = q * c + cross(axis, q) * s + axis * dot(axis, q) * (1. - c);
	VERTEX = vec3(m, 0.) + q + v * e; VERTEX.z = max(.01, VERTEX.z - 2.6 * t * t * .5);
}
void fragment() {
	vec3 c = mix(texture(back, UV).rgb, texture(front, UV).rgb, up);
	float rim = smoothstep(.72 - .35 * u, 1., UV2.x), burn = smoothstep(.15, .9, u);
	c = mix(c, ink * (1.6 - burn), clamp(rim * (1. - burn * .4) + .5 * smoothstep(.0, .08, .08 - u), 0., 1.));
	ALBEDO = mix(c, ink * .35, burn * .6);
	ALPHA = 1. - smoothstep(.55, 1., u + .25 * rim * u);
}
