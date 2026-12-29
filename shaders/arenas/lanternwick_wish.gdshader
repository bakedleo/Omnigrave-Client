shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled;
#include "res://shaders/arenas/lanternwick_wish.gdshaderinc"
varying float height;
varying float side;
varying float tone;
void vertex() {
	vec4 r = risen(INSTANCE_CUSTOM);
	float t = arena_time * .7 + INSTANCE_CUSTOM.z * 50., lean = .12 * sin(t);
	vec3 p = to_arena(VERTEX);
	height = p.z + .5;
	p.x += p.z * lean;
	side = NORMAL.x;
	tone = fract(INSTANCE_CUSTOM.z * 7.3);
	VERTEX = (VIEW_MATRIX * vec4(to_godot(r.xyz + p * INSTANCE_CUSTOM.y * .021 * r.w), 1.)).xyz;
	MODELVIEW_MATRIX = mat4(1.);
}
void fragment() {
	// The flame is at the open foot: bright there, deep orange at the crown.
	vec3 c = mix(vec3(1., .74, .3), vec3(.95, .25, .045), smoothstep(.05, .95, height));
	c = mix(c, c * vec3(1., .72, .8), step(.7, tone));
	ALBEDO = haze(c * (.9 + .16 * step(0., side)) * (.94 + .06 * sin(arena_time * 5. + tone * 60.)), -VERTEX.z * .5);
}
