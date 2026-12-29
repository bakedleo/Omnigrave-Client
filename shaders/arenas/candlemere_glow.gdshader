shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled;
// The warm air about each flame.
#include "res://shaders/place.gdshaderinc"
#include "res://shaders/arenas/candlemere_flicker.gdshaderinc"
uniform float wide = 17.;
varying vec2 on;
varying float light;
void vertex() {
	vec3 home = to_arena(MODEL_MATRIX[3].xyz) + hover(INSTANCE_CUSTOM) + vec3(0., 0., INSTANCE_CUSTOM.x * 1.3);
	light = flicker(INSTANCE_CUSTOM.z);
	on = VERTEX.xy * 2.;
	vec3 v = (VIEW_MATRIX * vec4(to_godot(home), 1.)).xyz;
	// It lies a little nearer than the flame, so that the wax doesn't cut it.
	v += normalize(-v) * INSTANCE_CUSTOM.x * 2.;
	VERTEX = v + vec3(VERTEX.xy * INSTANCE_CUSTOM.x * wide * (.86 + .2 * light), 0.);
	MODELVIEW_MATRIX = mat4(1.);
}
void fragment() {
	float s = max(0., 1. - length(on));
	ALBEDO = vec3(1., .40, .09) * (s * s * s * .52 + s * .05) * (.45 + .6 * light) * (1. - hazy * smoothstep(arena_haze_way.x, arena_haze_way.y, -VERTEX.z));
}
