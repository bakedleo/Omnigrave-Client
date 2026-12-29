shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled;
// Wild geese on their way south, high behind the roofs. INSTANCE_CUSTOM: the place in the skein, its own time.
#include "res://shaders/place.gdshaderinc"
void vertex() {
	vec4 k = INSTANCE_CUSTOM;
	float f = fract(arena_time / 95. + .32), t = arena_time * 5.2 + k.z * 6.;
	vec3 way = normalize(vec3(1., -.18, 0.)), side = vec3(-way.y, way.x, 0.), p = to_arena(VERTEX);
	// Wings beat with their tips; now and then all of them glide.
	float beat = sin(t) * smoothstep(-.3, .5, sin(arena_time * .4 + k.z));
	p.z += abs(p.y) * (.18 + .75 * beat);
	vec3 o = vec3(-75., 62., 20.) + way * (150. * f + k.x) + side * k.y + vec3(0., 0., .5 * sin(arena_time * .5 + k.z * 6.));
	VERTEX = (VIEW_MATRIX * vec4(to_godot(o + (way * p.x + side * p.y + vec3(0., 0., p.z)) * 1.15), 1.)).xyz;
	MODELVIEW_MATRIX = mat4(1.);
}
void fragment() { ALBEDO = vec3(.09, .06, .13); }
