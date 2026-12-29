shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, shadows_disabled;
// The soft dark under people and goods.
varying float strength;
void vertex() { strength = COLOR.r; }
void fragment() {
	float r = length(UV - .5) * 2.;
	ALBEDO = vec3(.012, .008, .03);
	ALPHA = .62 * strength * (1. - smoothstep(.25, 1., r));
}
