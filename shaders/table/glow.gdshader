// The light round a card: a thin bright line at its edge and a soft fall outside. `state`: colour, `power`: strength, `beat`: how much it breathes.
shader_type spatial;
render_mode unshaded, blend_premul_alpha, depth_draw_never, cull_disabled, shadows_disabled;

instance uniform vec4 tint : source_color = vec4(1.);
instance uniform float power = 0.;
instance uniform float beat = 0.;
uniform float aspect = .69;
uniform float radius = .03;
// How far the square reaches past the card, in parts of the card's height.
uniform float reach = .16;

void fragment() {
	vec2 size = vec2(aspect, 1.) + 2. * reach;
	vec2 p = (UV - .5) * size;
	vec2 q = abs(p) - vec2(aspect, 1.) / 2. + radius;
	float d = length(max(q, 0.)) + min(max(q.x, q.y), 0.) - radius;
	float w = fwidth(d);
	float line = smoothstep(.016 + w, .010, abs(d - .008));
	float fall = d > 0. ? pow(max(0., 1. - d / reach), 2.6) * .6 : 0.;
	float k = power * (1. - beat * .3 * (.5 + .5 * sin(TIME * 3.4)));
	float a = clamp(line + fall, 0., 1.) * k;
	ALBEDO = tint.rgb * a;
	ALPHA = a * mix(.35, 1., line);
}
