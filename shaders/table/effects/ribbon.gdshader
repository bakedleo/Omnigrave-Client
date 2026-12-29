// A band of light from one place to another: the arrow of an attack, the thread between links of a chain, the trail of something thrown.
shader_type spatial;
render_mode unshaded, blend_premul_alpha, depth_draw_never, cull_disabled, shadows_disabled, skip_vertex_transform, fog_disabled;
#include "common.gdshaderinc"

varying flat vec4 ink;
varying flat vec4 more; // kind, age 0 to 1, how long the way is, seconds
varying vec2 at;

vec3 way(vec3 from, vec3 v, float high, float s) { return from + v * s + vec3(0., high * 4. * s * (1. - s), 0.); }

void vertex() {
	vec3 from = MODEL_MATRIX[3].xyz, v = MODEL_MATRIX[0].xyz, a = MODEL_MATRIX[1].xyz;
	float high = a.x, wide = a.y, t = now - INSTANCE_CUSTOM.x, u = t / INSTANCE_CUSTOM.y, kind = INSTANCE_CUSTOM.z, s = UV.x;
	at = vec2(s, UV.y * 2. - 1.);
	ink = COLOR; more = vec4(kind, u, length(v), t);
	if (u < 0. || u >= 1.) VERTEX = vec3(0.);
	else {
		vec3 p = way(from, v, high, s), go = way(from, v, high, s + .01) - way(from, v, high, s - .01);
		if (kind > .5 && kind < 1.5) p += normalize(cross(go, vec3(0., 1., 0.)) + vec3(1e-5)) * (mist(vec2(s * more.z * 2.2, floor(t * 22.))) - .5) * .30 * sin(3.14159 * s);
		vec3 side = normalize(cross(go, INV_VIEW_MATRIX[3].xyz - p) + vec3(1e-6));
		VERTEX = (VIEW_MATRIX * vec4(p + side * at.y * wide, 1.)).xyz;
	}
}

void fragment() {
	float s = at.x, y = abs(at.y), kind = more.x, u = more.y, far = more.z, t = more.w, a = 0., hot = 0., cover = 0.;
	if (kind < .5) { // an arrow
		float seen = quick(t * 4.5), x = s * far, end = far * seen, head = min(.62, far * .4), back = end - x;
		float w = back < head ? back / head * .95 : mix(.12, .30, smoothstep(0., 1., s / max(seen, .01)));
		float f = fwidth(at.y) + .01;
		float body = smoothstep(w + f, w - f, y) * step(0., back), flow = .55 + .45 * smoothstep(.3, .9, fract(x * 1.1 - t * 2.2));
		a = body * mix(flow, 1., step(back, head)) * smoothstep(0., .5, x) + exp(-y * 3.4) * .32 * step(0., back) * smoothstep(0., .6, x);
		hot = smoothstep(w, w * .2, y) * .45 * body; cover = body * .35;
		a *= 1. - smoothstep(.0, 1., (u - .5) * 2.) * step(.5, u);
	}
	else if (kind < 1.5) { // a thread with a pulse running along it
		float head = quick(u * 2.2) * 1.15, d = head - s;
		a = (exp(-y * y * 60.) + exp(-y * 5.) * .35) * step(0., d) * (.35 + exp(-d * 5.)) * (1. - smoothstep(.5, 1., u)); hot = exp(-y * y * 90.) * exp(-d * 4.);
		a += exp(-pow(d / .05, 2.) - y * y * 5.) * step(u, .55); a *= smoothstep(0., .04, s) * smoothstep(1., .96, s);
	}
	else { // a comet
		float head = soft(u * 1.25), d = head - s, tail = exp(-max(0., d) * 5.) * step(0., d);
		a = (exp(-y * y * 24. / (tail + .1)) * tail + exp(-pow(d * far / .16, 2.) - y * y * 6.)) * (1. - smoothstep(.78, 1., u)); hot = exp(-d * 14.) * step(0., d) * exp(-y * y * 30.);
	}
	a *= ink.a;
	ALBEDO = mix(ink.rgb, vec3(1.), clamp(hot, 0., 1.) * .85) * a;
	ALPHA = clamp(cover * ink.a, 0., 1.) * a;
}
