shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled;
#include "res://shaders/arenas/lanternwick_wish.gdshaderinc"
varying float level;
void vertex() {
	vec4 r = risen(INSTANCE_CUSTOM);
	level = r.w;
	VERTEX = (VIEW_MATRIX * vec4(to_godot(r.xyz), 1.)).xyz + vec3(VERTEX.xy * INSTANCE_CUSTOM.y * .1, 0.);
	MODELVIEW_MATRIX = mat4(1.);
}
void fragment() {
	float k = max(0., 1. - length(UV - .5) * 2.);
	ALBEDO = vec3(1., .36, .07) * (k * k * .32) * level;
}
