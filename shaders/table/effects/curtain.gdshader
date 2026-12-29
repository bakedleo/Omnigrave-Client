// Light that stands up from a ring on the cloth. own: 0 a veil, 1 flames, 2 wind that turns.
shader_type spatial;
render_mode unshaded, blend_premul_alpha, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;
#include "common.gdshaderinc"
varying flat vec4 ink;
varying flat vec4 more;

void vertex() {
	float t = now - INSTANCE_CUSTOM.x, u = t / INSTANCE_CUSTOM.y;
	ink = COLOR; more = vec4(INSTANCE_CUSTOM.z, u, INSTANCE_CUSTOM.w, t);
	if (u < 0. || u >= 1.) VERTEX = vec3(0.);
	else VERTEX *= vec3(vec2(1. + (INSTANCE_CUSTOM.z > 1.5 ? VERTEX.z * .25 : .04 * VERTEX.z)) * mix(.8, 1., quick(u * 3.)), quick(u * 2.6));
}

void fragment() {
	float y = 1. - UV.y, w = UV.x * 24., u = more.y, t = more.w, a, hot;
	// The noise closes round the ring.
	float seam = smoothstep(0., .08, UV.x) * smoothstep(1., .92, UV.x);
	if (more.x < .5) { float n = mix(.5, mist(vec2(w * 1.3 + more.z * 30., t * .8)) * .7 + mist(vec2(w * 3.7, t * 1.6)) * .3, seam); a = pow(1. - y, 1.8) * (.15 + 1.1 * n * n); hot = pow(1. - y, 6.) * n; }
	else if (more.x < 1.5) { float n = mix(.5, clouds(vec2(w, y * 1.6 - t * 3.2)), seam), h = 1.05 - y - (1. - n) * .75; a = smoothstep(0., .35, h) * .8; hot = smoothstep(.35, .8, h); }
	else { float n = mix(.4, mist(vec2(w * .5 - t * 6. + y * 5., y * 9.)), seam); a = smoothstep(.55, .95, n) * (1. - y) * 1.1; hot = 0.; }
	a *= stay(u, .1, .45) * ink.a * .7;
	ALBEDO = mix(ink.rgb, vec3(1.), hot * .6) * a;
	ALPHA = 0.;
}
