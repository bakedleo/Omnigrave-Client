// The soft shadow a card throws on the cloth. The higher it floats, the wider and fainter.
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled;
varying vec4 kind;

void vertex() { kind = INSTANCE_CUSTOM; }
void fragment() {
	// kind: half width, half height, blur, strength; the square reaches one blur past the card.
	vec2 p = (UV - .5) * 2. * (kind.xy + kind.z);
	vec2 q = abs(p) - kind.xy + kind.z * .5;
	float d = length(max(q, 0.)) + min(max(q.x, q.y), 0.);
	ALBEDO = vec3(0.);
	ALPHA = kind.w * smoothstep(kind.z, 0., d);
}
