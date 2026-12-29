// A card on its way out of play. It gathers out of glowing dust as `whole` goes to 1; `twist` turns it into a swirl.
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_back, shadows_disabled, fog_disabled;
#include "common.gdshaderinc"
uniform sampler2D front : source_color, filter_linear_mipmap, hint_default_black;
uniform sampler2D back : source_color, filter_linear_mipmap, hint_default_black;
uniform float whole = 1.;
uniform float twist = 0.;
uniform float chance = 0.;
uniform vec3 ink = vec3(1., .5, .2);

void vertex() {
	float r = length(VERTEX.xy);
	if (twist > 0.) { VERTEX.xy = turned(twist * (1.2 - r) * 3.) * VERTEX.xy * (1. - .45 * twist); }
}
void fragment() {
	float n = clouds(UV * vec2(3., 4.3) + chance * 40.), d = whole * 1.1 - .1 - n * .9, soft_ = fwidth(d) + .22;
	vec3 c = UV2.x < .5 ? texture(front, UV).rgb : UV2.x < 1.5 ? texture(back, UV).rgb : vec3(.6, .57, .5);
	float edge = smoothstep(.22, 0., d) * (1. - smoothstep(.9, 1., whole));
	ALBEDO = mix(c, mix(ink, vec3(1.), edge * .4) * 1.5, clamp(edge + twist * .4, 0., 1.));
	ALPHA = smoothstep(0., soft_, d);
}
