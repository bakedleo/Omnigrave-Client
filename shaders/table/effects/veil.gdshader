// Light over a card's face, thin enough to read through. kind: 0 a gleam runs over it, 1 a blow, 2 it loses its power, 3 many colours, 4 its rim glows, 5 strength runs up, 6 and down.
shader_type spatial;
render_mode unshaded, blend_premul_alpha, depth_draw_never, cull_back, shadows_disabled, fog_disabled;
#include "common.gdshaderinc"
uniform float birth = 0.;
uniform float life = 1.;
uniform float kind = 0.;
uniform float aspect = .69;
uniform vec4 ink : source_color = vec4(1.);

void vertex() { VERTEX.z += .004; }
void fragment() {
	float u = (now - birth) / life;
	if (UV2.x > 1.5 || u < 0. || u >= 1.) discard;
	vec2 q = vec2(min(UV.x, 1. - UV.x) * aspect, min(UV.y, 1. - UV.y));
	float rim = exp(-min(q.x, q.y) * 16.), a = 0., cover = 0.; vec3 c = ink.rgb;
	float d = UV.x * .8 + (1. - UV.y) * .6 - mix(-.4, 1.9, soft(u));
	if (kind < .5) { a = exp(-pow(d / .09, 2.)) * .5 + exp(-pow((d + .22) / .03, 2.)) * .25 + rim * .7 * (1. - u); c = mix(c, vec3(1.), exp(-pow(d / .07, 2.)) * .7); }
	else if (kind < 1.5) { a = pow(1. - u, 2.5) * (.32 + .7 * rim); c = mix(c, vec3(1.), .6); }
	else if (kind < 2.5) {
		float n = clouds(UV * vec2(4., 6.)), e = stay(u, .12, .55);
		cover = .45 * e; a = (.12 + rim * .5 + smoothstep(.05, .0, abs(n - .5)) * .5) * e;
	}
	else if (kind < 3.5) { vec3 hue = .5 + .5 * cos(6.28 * (d * 1.6 + vec3(0., .33, .67))); a = (.22 * smoothstep(.75, .1, abs(d)) + rim * .8) * stay(u, .1, .5); c = mix(hue, ink.rgb, .35); }
	else if (kind < 4.5) { a = rim * stay(u, .15, .3) * (.9 + .1 * sin(now * 20.)); }
	else {
		float way = kind < 5.5 ? 1. : -1., y = (1. - UV.y) * way - u * 1.6, x = abs(fract(UV.x * 3. * aspect * 1.4) - .5);
		float s = fract(y * 2.6 + x * way * .9); a = (smoothstep(.0, .1, s) * smoothstep(.32, .2, s) * .4 + rim * .5) * stay(u, .15, .5);
	}
	a *= ink.a;
	ALBEDO = c * a; ALPHA = clamp(cover * ink.a, 0., 1.);
}
