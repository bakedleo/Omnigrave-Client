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
		// Spellwork jumps, water sways.
		if (kind > 15.5 && kind < 16.5) p += normalize(cross(go, vec3(0., 1., 0.)) + vec3(1e-5)) * (mist(vec2(s * more.z * 3.1, floor(t * 15.) * 3.7)) - .5) * .34 * smoothstep(0., .1, s) * smoothstep(1., .8, s);
		if (kind > 12.5 && kind < 13.5) p += normalize(cross(go, vec3(0., 1., 0.)) + vec3(1e-5)) * sin(s * more.z * 2.4 - t * 6.) * .10 * smoothstep(0., .1, s) * smoothstep(1., .75, s);
		if (kind > .5 && kind < 1.5) p += normalize(cross(go, vec3(0., 1., 0.)) + vec3(1e-5)) * (mist(vec2(s * more.z * 2.2, floor(t * 22.))) - .5) * .30 * sin(3.14159 * s);
		vec3 side = normalize(cross(go, INV_VIEW_MATRIX[3].xyz - p) + vec3(1e-6));
		VERTEX = (VIEW_MATRIX * vec4(p + side * at.y * wide, 1.)).xyz;
	}
}

void fragment() {
	float s = at.x, y = abs(at.y), kind = more.x, u = more.y, far = more.z, t = more.w, a = 0., hot = 0., cover = 0.;
	vec3 tint = ink.rgb;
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
	else if (kind > 9.5) { // an arena's own arrow: always the same head, each its own body
		float seen = quick(t * 4.5), x = s * far, end = far * seen, head = min(.66, far * .4), back = end - x, style = kind - 10., f = fwidth(at.y) + .01, Y = at.y;
		float tip = smoothstep(back / head * .95 + f, back / head * .95 - f, y) * step(0., back) * step(back, head), notch = smoothstep(.0, .06, head * (1.22 - .55 * y) - back);
		tip *= notch; float on = step(head * .8, back) * smoothstep(0., .5, x), body = 0., v = x - t * 1.7;
		if (style < .5) { // petals and moonlight
			float w = .20 + .05 * sin(v * 3.), veil = exp(-y * y * 26.) * .55; vec2 g = vec2(fract(v * 1.9) - .5, Y * 1.15 + .34 * sin(floor(v * 1.9) * 2.4)); g = turned(floor(v * 1.9) * 1.7 + t) * g;
			float petal = smoothstep(.03, -.03, length(g * vec2(1., 1.9)) - .27); body = veil + petal; hot = petal * .45 + .25 * veil * step(y, w); cover = .3 * petal;
		}
		else if (style < 1.5) { // molten
			float n = clouds(vec2(v * 2.4, Y * 2.2)), w = .28 + .12 * n; float b = smoothstep(w + f, w - f, y); body = b; hot = smoothstep(.55, .75, n) * .75 * b; tint *= mix(.35, 1.25, smoothstep(.38, .55, n)); cover = .75 * b; body += exp(-y * 4.) * .3;
		}
		else if (style < 2.5) { // a string of lanterns
			vec2 g = vec2((fract(v * 1.35) - .5) / 1.35 * 2.6, Y); float lamp = smoothstep(.36, .30, length(g * vec2(1., .85))); body = lamp + exp(-dot(g, g) * 4.5) * .5 + smoothstep(.06, .02, y) * .6; hot = lamp * smoothstep(.34, .0, length(g)) * .8; cover = lamp * .4;
		}
		else if (style < 3.5) { // a current
			float n = mist(vec2(v * 3., Y * 3.)), b = smoothstep(.36 + f, .36 - f, y + .14 * (n - .5)), foam = smoothstep(.24, .34, y + .14 * (n - .5)) * b + smoothstep(.72, .8, mist(vec2(v * 9., Y * 6.))) * b; body = b * .55 + foam * .7; hot = foam * .8; cover = .4 * b;
		}
		else if (style < 4.5) { // the course on a chart
			float b = smoothstep(.17 + f, .17 - f, y) * smoothstep(.62, .56, abs(fract(v * 1.5) - .5) * 2.); body = b; cover = .75; hot = .1;
		}
		else if (style < 5.5) { // the line of a target: a thin beam, marks that run ahead
			float mark = smoothstep(.10, .04, abs(fract(v * 1.6 + y * .30) - .5)) * step(y, .55); body = exp(-y * y * 420.) + exp(-y * 7.) * .3 + mark * .75; hot = exp(-y * y * 500.) * .9 + mark * .3;
		}
		else if (style < 6.5) { // spellwork
			body = exp(-y * 24.) * 1.4 + exp(-y * 4.) * .35 * (.7 + .3 * sin(t * 40.)); hot = exp(-y * 30.);
		}
		else { // what flows from a barrel
			float n = mist(vec2(v * 2.2, Y * 1.5)), b = smoothstep(.34 + f, .34 - f, y + .10 * (n - .5)), foam = smoothstep(.66, .74, mist(vec2(v * 8., Y * 5.))) * b + smoothstep(.10, .24, Y + .10 * (n - .5)) * b; body = b; hot = foam * .85; cover = .7 * b;
		}
		a = body * on + tip * .95 + exp(-y * 3.4) * .22 * step(0., back) * smoothstep(0., .6, x); hot = mix(hot, .28 + .35 * smoothstep(.5, .0, y), tip); cover = max(cover * on, tip * .45);
		a *= 1. - smoothstep(.0, 1., (u - .5) * 2.) * step(.5, u);
	}
	else { // a comet
		float head = soft(u * 1.25), d = head - s, tail = exp(-max(0., d) * 5.) * step(0., d);
		a = (exp(-y * y * 24. / (tail + .1)) * tail + exp(-pow(d * far / .16, 2.) - y * y * 6.)) * (1. - smoothstep(.78, 1., u)); hot = exp(-d * 14.) * step(0., d) * exp(-y * y * 30.);
	}
	a *= ink.a;
	ALBEDO = mix(tint, vec3(1.), clamp(hot, 0., 1.) * .85) * a;
	ALPHA = clamp(cover * ink.a, 0., 1.) * a;
}
