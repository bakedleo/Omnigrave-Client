shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
// The sea from within, all round the eye: blue that deepens with the distance and with the depth, and overhead the moving skin of the surface with the sun in it.
#include "res://shaders/arenas/pearlwater_sea.gdshaderinc"
uniform vec3 deep = vec3(.004, .068, .162);
uniform vec3 high = vec3(.078, .479, .604);
uniform vec3 skin = vec3(.578, .905, .855);
uniform float fine = 1.;
varying vec3 d;

void vertex() {
	d = to_arena(VERTEX);
	VERTEX = mat3(VIEW_MATRIX) * VERTEX * 900.;
	MODELVIEW_MATRIX = mat4(1.);
}

void fragment() {
	vec3 v = normalize(d);
	float h = v.z;
	vec3 c = mix(sea_haze, deep, smoothstep(-.02, -.7, h));
	c = mix(c, high, smoothstep(.05, .62, h));
	// Broad slow bands of light and shade out in the blue.
	float an = atan(v.x, v.y), band = t_noise(vec2(an * 5. + h * 3.5 + arena_time * .025, h * 1.5 + arena_time * .01)).x;
	c *= 1. + (.16 * smoothstep(.45, .7, band) - .08 * smoothstep(.5, .3, band)) * smoothstep(-.1, .15, h);
	if (h > .1) {
		vec2 q = v.xy / h * 5.;
		vec4 w = t_noise(q * .6 + vec2(arena_time * .12, 0.));
		q += 1.6 * w.xy;
		float s = pow(max(0., dot(v, SUN)), 7.), n = smoothstep(.09, .045, abs(t_noise(q + arena_time * .1).z - .5));
		if (fine > .5) n = max(n, .6 * smoothstep(.06, .03, abs(t_noise(q * 1.9 - arena_time * .13).w - .5)));
		float lid = smoothstep(.2, .7, h), day = smoothstep(.5, .56, s + .18 * n) * smoothstep(.22, .5, h);
		c = mix(c, skin, clamp(lid * (.16 + .42 * n) + .6 * day, 0., 1.));
		c += vec3(.5, .62, .5) * smoothstep(.78, .98, s + .12 * n) * lid;
	}
	ALBEDO = c;
}
