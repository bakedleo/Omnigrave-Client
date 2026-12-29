shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
// Northern lights: curtains that wander over the mountains, green at their hem and violet above. UV: along and up; COLOR.r: which curtain.
#include "res://shaders/place.gdshaderinc"
#include "res://shaders/noise.gdshaderinc"
uniform float power = 1.;
varying float which;

void vertex() {
	which = COLOR.r * 10.;
	float t = arena_time * .03, u = UV.x * 9. + which * 4.;
	vec2 fold = vec2(g_noise(vec2(u, t + which)) - .5, g_noise(vec2(u * 2.3, t * 1.7 - which)) - .5);
	VERTEX.xyz += vec3(fold.x * 420., fold.x * 200. + fold.y * 160., fold.y * 130.);
}

void fragment() {
	float x = UV.x * 9. + which * 7., t = arena_time, bend = g_noise(vec2(x * 1.4, t * .07)) * 3.;
	float ray = .30 + .70 * pow(g_noise(vec2(x * 9. + bend * 4., t * .22 + which)), 1.6) * 1.6, fine = .75 + .5 * g_noise(vec2(x * 34. + bend * 9., t * .5));
	float patch_ = smoothstep(.30, .72, g_noise(vec2(x * .55 - t * .025, which * 3. + t * .02))), v = UV.y;
	float body = smoothstep(0., .07, v) * exp(-v * mix(2.2, 5., g_noise(vec2(x * 3., t * .1 + 5.)))) * (1. - smoothstep(.75, 1., v));
	vec3 c = mix(vec3(.10, .92, .50), vec3(.12, .55, .78), smoothstep(.08, .4, v));
	c = mix(c, vec3(.52, .22, .82), smoothstep(.32, .75, v)) + vec3(.75, .28, .42) * smoothstep(.07, .0, v) * .5;
	ALBEDO = c * body * ray * fine * patch_ * power * smoothstep(0., .12, UV.x) * smoothstep(1., .88, UV.x);
}
