shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
// The shine about the pearl: a soft disc and slow rays that breathe.
#include "res://shaders/place.gdshaderinc"
varying vec2 on;
void vertex() {
	on = VERTEX.xy * 2.;
	float size = length(MODEL_MATRIX[0].xyz);
	VERTEX = (VIEW_MATRIX * vec4(MODEL_MATRIX[3].xyz, 1.)).xyz;
	VERTEX = VERTEX * (1. - size * .3 / max(1., length(VERTEX))) + vec3(on * size * .5, 0.);
	MODELVIEW_MATRIX = mat4(1.);
}
void fragment() {
	float r = length(on), a = atan(on.y, on.x), rays = .5 + .5 * sin(a * 6. + arena_time * .13) * sin(a * 4. - arena_time * .19);
	float k = exp(-r * r * 5.) * .32 + max(0., 1. - r) * smoothstep(.55, 1., rays) * .12;
	ALBEDO = vec3(.62, .86, 1.) * k * max(0., 1. - r) * (.82 + .18 * sin(arena_time * .9));
}
