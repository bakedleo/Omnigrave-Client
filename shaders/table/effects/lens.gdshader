// Over the whole picture, at its edges only: a blow to the player, the end of a game.
shader_type spatial;
render_mode unshaded, blend_premul_alpha, depth_draw_never, depth_test_disabled, cull_disabled, shadows_disabled, fog_disabled;
#include "common.gdshaderinc"
uniform float birth = 0.;
uniform float life = .6;
uniform float power = 0.;
// 0 pain, 1 victory, 2 defeat
uniform float kind = 0.;
uniform vec4 ink : source_color = vec4(1., .1, .1, 1.);
varying vec2 at;

void vertex() { at = VERTEX.xy * 2.; POSITION = vec4(at, 1., 1.); }
void fragment() {
	float u = clamp((now - birth) / life, 0., 1.), r = length(at * vec2(.86, .9)), w = atan(at.y, at.x);
	float n = mist(vec2(w * 4., now * 1.5)), k, cover = 0.;
	if (kind < .5) { k = smoothstep(.72 - .12 * n, 1.35, r) * pow(1. - u, 1.6) * smoothstep(0., .06, u); cover = .5; }
	else if (kind < 1.5) { k = smoothstep(.6, 1.5, r + pow(mist(vec2(w * 9., now * .4)), 2.) * .3) * stay(u, .15, .4) * .8; }
	else { k = smoothstep(.45, 1.4, r + .15 * n) * stay(u, .3, .6); cover = 1.; }
	k *= power * ink.a;
	ALBEDO = ink.rgb * k * (kind > 1.5 ? .25 : .8); ALPHA = clamp(k * cover, 0., .85);
}
