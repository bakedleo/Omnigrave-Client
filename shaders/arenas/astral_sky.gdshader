shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, shadows_disabled, fog_disabled;
// The far sky: nebulas, the band of our galaxy, dust of stars. Painted beforehand; a pixel only looks it up.
#include "res://shaders/arenas/astral_far.gdshaderinc"
uniform sampler2D sky : source_color, filter_linear, repeat_enable;
varying vec3 way;

void vertex() {
	way = VERTEX;
	POSITION = far_off(VERTEX, VIEW_MATRIX, PROJECTION_MATRIX);
}

void fragment() {
	vec3 d = normalize(way);
	vec3 c = textureLod(sky, on_ball(d), 0.).rgb;
	ALBEDO = c + (g_hash(FRAGCOORD.xy) - .5) * .0025;
	ALPHA = 1.;
}
