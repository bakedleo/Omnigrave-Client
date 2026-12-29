shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled;
// Soft light: round a lamp (it turns to the eye) or on the cobbles under it. COLOR is its colour; INSTANCE_CUSTOM: which one, where between
// two poles (0: it hangs from none), 1 when it lies on the ground, how much it breathes.
#include "res://shaders/arenas/lanternwick_strung.gdshaderinc"
varying float level;
void vertex() {
	vec4 k = INSTANCE_CUSTOM;
	level = 1. + k.w * sin(k.x * 2.64 + arena_time * 2.1);
	vec3 o = to_arena(MODEL_MATRIX[3].xyz);
	if (k.y > 0.) o = strung(o, k.y);
	vec2 size = vec2(length(MODEL_MATRIX[0].xyz), length(MODEL_MATRIX[1].xyz));
	if (k.z > .5) VERTEX = (VIEW_MATRIX * vec4(to_godot(o + mat3(vec3(1., 0., 0.), vec3(0., 1., 0.), vec3(0., 0., 1.)) * vec3(VERTEX.xy * size, 0.)), 1.)).xyz;
	else VERTEX = (VIEW_MATRIX * vec4(to_godot(o), 1.)).xyz + vec3(VERTEX.xy * size, 0.);
	MODELVIEW_MATRIX = mat4(1.);
}
void fragment() {
	float r = length(UV - .5) * 2., k = max(0., 1. - r);
	ALBEDO = COLOR.rgb * level * (k * k * .55 + pow(k, 5.) * .75);
}
