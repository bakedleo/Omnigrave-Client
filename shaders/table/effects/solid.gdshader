// Solid things of a fight: lit by one light like the rest of the table, dark at their lower side, bright at their rim. COLOR.a: how much a face glows by itself.
shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled, fog_disabled;
#include "common.gdshaderinc"
uniform vec3 glow : source_color = vec3(1., .5, .2);
uniform float heat = 1.;
uniform float moon = 0.;
varying vec3 own;
varying vec3 face;

void vertex() { own = VERTEX; face = (MODEL_NORMAL_MATRIX * NORMAL); }
void fragment() {
	vec3 n = normalize(face), v = normalize((INV_VIEW_MATRIX * vec4(VIEW, 0.)).xyz);
	if (dot(n, v) < 0.) n = -n;
	const vec3 key = vec3(-.46, .74, .49);
	vec3 base = COLOR.rgb * COLOR.rgb;
	if (moon > .5) {
		// Its seas, its craters, and night at one side.
		vec3 o = normalize(own);
		float seas = smoothstep(.36, .72, mist(o.xy * 1.5 + o.z * .9 + 4.) * .75 + mist(o.xy * 3.3 + o.z * 1.7) * .25), pits = 0., lips = 0., px = length(fwidth(o)) + .012;
		for (int i = 0; i < 9; i++) { // craters spread over the ball, each a dark bowl with a bright lip
			float k = float(i), z = 1. - 2. * (k + .5) / 9., b = k * 2.4 + 1., wide = .10 + .16 * fract(k * .618);
			float d = distance(o, vec3(cos(b) * sqrt(1. - z * z), sin(b) * sqrt(1. - z * z), z));
			pits += smoothstep(wide + px, wide - .06 - px, d); lips += smoothstep(.035 + px, 0., abs(d - wide));
		}
		float sun = smoothstep(-.45, .75, dot(n, key));
		vec3 c = (mix(vec3(.96, .95, .92), vec3(.62, .67, .82), seas * .7) * (1. - .20 * pits) + .07 * lips) * mix(vec3(.16, .20, .38), vec3(.94), sun);
		ALBEDO = c * c + glow * pow(1. - max(0., dot(n, v)), 3.) * .35;
	}
	else {
		float k = dot(n, key), sun = smoothstep(-.12, .55, k), sky = .5 + .5 * n.y;
		vec3 c = base * mix(vec3(.30, .27, .36), vec3(1.16, 1.08, .98), sun) * mix(.72, 1.1, sky);
		c += base * pow(max(0., dot(n, normalize(key + v))), 26.) * 1.2 + mix(vec3(.10), glow * .5, .7) * pow(1. - max(0., dot(n, v)), 3.);
		ALBEDO = mix(c, base * (1. + .9 * heat) + glow * .15 * heat, COLOR.a);
	}
}
