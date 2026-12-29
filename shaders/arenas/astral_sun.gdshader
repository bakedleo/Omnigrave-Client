shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
// The sun: a white disc, a corona whose streamers turn slowly, and a wide warm breath of light.
#include "res://shaders/arenas/astral_far.gdshaderinc"
varying vec3 way;

void vertex() {
	way = VERTEX;
	POSITION = far_off(VERTEX, VIEW_MATRIX, PROJECTION_MATRIX);
}

void fragment() {
	vec3 d = normalize(way), u = normalize(cross(sun, vec3(0., 0., 1.))), v = cross(sun, u);
	vec2 p = vec2(dot(d, u), dot(d, v));
	float r = length(p), a = atan(p.y, p.x);
	vec2 q = vec2(cos(a), sin(a));
	float rays = g_noise3(vec3(q * 5., arena_time * .05)) * .6 + g_noise3(vec3(q * 13., 7. - arena_time * .08)) * .4;
	vec3 c = vec3(1., .93, .78) * 5. * (1. - smoothstep(.029, .034, r));
	c += vec3(1., .74, .42) * exp(-r * 21.) * (.45 + 1.1 * rays * rays);
	c += vec3(1., .56, .28) * exp(-r * 6.) * .13;
	c += vec3(1., .80, .55) * .42 * (exp(-abs(p.y) * 260. - abs(p.x) * 7.) + .6 * exp(-abs(p.x) * 260. - abs(p.y) * 12.));
	// Gone before the edge of what is drawn.
	ALBEDO = seen(c) * (1. - smoothstep(.38, .55, r));
}
