shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
// A smaller world far away: a painted ball in two steps of daylight, with a breath of air if it has one.
#include "res://shaders/arenas/astral_far.gdshaderinc"
uniform sampler2D map : source_color, filter_linear_mipmap, repeat_enable;
uniform vec3 centre;
uniform float size = .06;
uniform mat3 globe;
uniform float spin = .001;
uniform vec3 air = vec3(0.);
uniform float ringed = 0.;
varying vec3 way;

void vertex() {
	way = VERTEX;
	POSITION = far_off(VERTEX, VIEW_MATRIX, PROJECTION_MATRIX);
}

void fragment() {
	vec3 d = normalize(way), q = (d - centre * dot(d, centre)) / size;
	float r = length(q), px = max(fwidth(r), 1e-4), body = 1. - smoothstep(1. - px, 1. + px, r);
	vec3 n = normalize(q - centre * sqrt(max(0., 1. - r * r))), p = globe * n;
	float day = dot(n, sun), facing = max(0., dot(n, -centre)), lod = max(0., log2(px / max(.25, facing) * 163.) - .4);
	vec3 c = textureLod(map, on_ball(p) + vec2(arena_time * spin, 0.), lod).rgb;
	if (ringed > 0.) {
		vec3 pole = transpose(globe) * vec3(0., 0., 1.);
		float along = -dot(n, pole) / dot(sun, pole), w = length(n + sun * along);
		c *= 1. - .5 * step(0., along) * smoothstep(1.32, 1.4, w) * (1. - smoothstep(1.85, 1.95, w));
	}
	c = c * max(.02, daylight(day)) + air * pow(1. - facing, 3.) * max(0., day + .15) * .8;
	float halo = exp(-max(0., r - 1.) * 11.) * max(0., dot(normalize(q), sun) * .7 + .45) * dot(air, vec3(.8));
	ALPHA = max(body, clamp(halo, 0., 1.) * (1. - smoothstep(1.35, 1.5, r)));
	ALBEDO = mix(air / max(max(air.r, max(air.g, air.b)), .001), seen(c), body);
}
