shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled;
// Dust that hangs in the cabin and only shows where the sun comes in (kind 0), and the glow of the two lamps on the rim of the table (kind 1, 2).
#include "res://shaders/arenas/astral_room.gdshaderinc"
varying vec2 on;
varying vec3 light;
void vertex() {
	vec3 p = to_arena(MODEL_MATRIX[3].xyz);
	vec4 k = INSTANCE_CUSTOM;
	float t = arena_time, size;
	if (k.w < .5) {
		p += vec3(sin(t * .07 + k.x * 40.) * 2.2, cos(t * .06 + k.y * 40.) * 2.2, sin(t * .05 + k.z * 40.) * 1.6);
		size = .035 + .06 * k.z;
		light = vec3(1., .86, .62) * outside(p, sun, .006) * (.35 + .65 * pow(.5 + .5 * sin(t * (.4 + k.x) + k.y * 60.), 3.));
	} else {
		float f = fract(t * .42 + k.x), beat = exp(-f * 3.2) * smoothstep(0., .06, f);
		size = .55;
		light = (k.w < 1.5 ? vec3(.25, .60, 1.) : vec3(1., .55, .16)) * (.12 + .8 * beat);
	}
	on = VERTEX.xy * 2.;
	VERTEX = (VIEW_MATRIX * vec4(to_godot(p), 1.)).xyz + vec3(VERTEX.xy * size * step(.004, light.x + light.z), 0.);
	MODELVIEW_MATRIX = mat4(1.);
}
void fragment() {
	float s = max(0., 1. - length(on));
	ALBEDO = light * s * s;
}
