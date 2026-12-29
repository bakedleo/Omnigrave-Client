shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
// Clear stars. The origin of each is its way, its first column its size; COLOR its light, COLOR.a its own beat. The great ones have a cross of light.
#include "res://shaders/arenas/astral_far.gdshaderinc"
varying vec2 on;
varying vec3 light;
varying float great;

void vertex() {
	vec3 way = to_arena(MODEL_MATRIX[3].xyz);
	float size = length(MODEL_MATRIX[0].xyz), least = 2.6 / VIEWPORT_SIZE.y / PROJECTION_MATRIX[1][1], beat = COLOR.a * 90.;
	great = step(.004, size);
	// Too small for a pixel: it stays a pixel and gives less light.
	light = COLOR.rgb * COLOR.rgb * min(1., size / least) * (.82 + .18 * sin(arena_time * (.8 + 2.6 * COLOR.a) + beat));
	size = max(size, least);
	on = VERTEX.xy;
	vec3 p = mat3(VIEW_MATRIX) * to_godot(turn * way) + vec3(VERTEX.xy * size, 0.);
	POSITION = PROJECTION_MATRIX * vec4(p, 1.);
	POSITION.z = POSITION.w * 1e-7;
}

void fragment() {
	float r = length(on), core = 1. - smoothstep(mix(.25, .05, great), mix(1., .16, great), r);
	vec2 a = abs(on);
	float cross_ = great * (exp(-a.x * 34. - a.y * 4.6) + exp(-a.y * 34. - a.x * 4.6) + .10 * exp(-r * 5.)) * (1. - smoothstep(.75, 1., r));
	ALBEDO = light * (core + cross_);
}
