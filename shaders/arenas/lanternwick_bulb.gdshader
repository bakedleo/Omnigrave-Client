shader_type spatial;
render_mode unshaded, cull_back, shadows_disabled;
// The bulbs on the strings. INSTANCE_CUSTOM: which one, and where between its poles.
#include "res://shaders/arenas/lanternwick_strung.gdshaderinc"
varying float level;
varying vec3 tone;
void vertex() {
	vec3 o = to_arena(MODEL_MATRIX[3].xyz) - 0.;
	vec3 moved = strung(o, INSTANCE_CUSTOM.y) - o;
	vec3 w = (MODEL_MATRIX * vec4(VERTEX, 1.)).xyz + to_godot(moved);
	level = 1. + .12 * sin(INSTANCE_CUSTOM.x * 2.64 + arena_time * 2.1);
	tone = COLOR.rgb;
	VERTEX = (VIEW_MATRIX * vec4(w, 1.)).xyz;
	NORMAL = normalize((VIEW_MATRIX * vec4(mat3(MODEL_MATRIX) * NORMAL, 0.)).xyz);
	MODELVIEW_MATRIX = mat4(1.);
}
void fragment() { ALBEDO = tone * level * mix(.82, 1.12, smoothstep(.25, .75, NORMAL.z)); }
