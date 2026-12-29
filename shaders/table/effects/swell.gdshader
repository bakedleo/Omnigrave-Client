// Water, ale and molten rock that stand up from the table: a crown, a rolling wave, a fountain. A net of points that is bent here; the instance's x and y are its half widths, z its height.
shader_type spatial;
render_mode unshaded, blend_premul_alpha, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;
#include "common.gdshaderinc"
varying flat vec4 ink;
varying flat vec4 more; // kind, age 0 to 1, chance, seconds
varying vec3 face;
varying flat float ahead; // how far the eye looks at the front of a wave, below 0 at its back
varying vec2 net; // round or across, and along

vec3 bent(vec2 q, float kind, float u, float own, float t) {
	if (kind < .5 || kind > 1.5) {
		float a = q.x * 6.28318, v = q.y, s = own * 20.;
		float lobe = .5 + .5 * sin(a * 7. + s) * sin(a * 3. + s * 2.3 + t) , fine = .5 + .5 * sin(a * 13. + s * 3. - t * 2.);
		if (kind < .5) { // a crown that flares and falls back
			float R = .22 + .50 * quick(u * 1.35), H = sin(3.14159 * pow(clamp(u * 1.12, 0., 1.), .62)) * (.42 + .42 * lobe + .16 * fine), r = R + (.05 + .30 * quick(u * 1.6)) * v * v;
			return vec3(cos(a) * r, sin(a) * r, H * (v - .16 * v * v * v));
		}
		// a fountain of molten rock: tongues of different height
		float H = quick(u * 3.) * (1. - soft((u - .35) / .65)) * (.35 + .55 * pow(lobe, 1.4) + .15 * fine), r = .24 * quick(u * 4.) + .10 * v + .46 * v * v * v * quick(u * 2.);
		return vec3(cos(a) * r, sin(a) * r, H * v);
	}
	// a wave: its back rises, its head curls over
	float y = q.x * 2. - 1., v = q.y, go = soft(u * 1.2), up = sin(3.14159 * pow(clamp(u * 1.05, 0., 1.), .8)), tall = up * (1. - y * y * y * y) * (.82 + .18 * sin(y * 6. + own * 20. + t * 2.)) + .001;
	float x0 = mix(-.72, .62, go) - .16 * y * y + .035 * sin(y * 11. + own * 9.);
	if (v < .6) { float k = v / .6; return vec3(x0 - .55 * (1. - k), y, tall * pow(k, 2.1)); }
	float f = (v - .6) / .4 * 2.3, rz = .36 * tall * (1. - .10 * f), rx = .11 * tall * (1. - .10 * f);
	return vec3(x0 + rx * sin(f), y, tall - rz + rz * cos(f));
}

void vertex() {
	float t = now - INSTANCE_CUSTOM.x, u = t / INSTANCE_CUSTOM.y, kind = INSTANCE_CUSTOM.z, own = INSTANCE_CUSTOM.w;
	ahead = dot(normalize(MODEL_MATRIX[0].xyz), normalize(INV_VIEW_MATRIX[3].xyz - MODEL_MATRIX[3].xyz));
	ink = COLOR; more = vec4(kind, u, own, t); net = UV;
	if (u < 0. || u >= 1.) VERTEX = vec3(0.);
	else {
		vec3 p = bent(UV, kind, u, own, t), a = bent(UV + vec2(.012, 0.), kind, u, own, t) - p, b = bent(UV + vec2(0., .02), kind, u, own, t) - p;
		VERTEX = p; face = MODEL_NORMAL_MATRIX * normalize(cross(a, b) + vec3(0., 0., 1e-5));
	}
}

void fragment() {
	float kind = more.x, u = more.y, own = more.z, t = more.w, v = net.y, a = net.x * 6.28318;
	vec3 n = normalize(face), eye = normalize((INV_VIEW_MATRIX * vec4(VIEW, 0.)).xyz);
	if (dot(n, eye) < 0.) n = -n;
	const vec3 key = vec3(-.46, .74, .49);
	float sun = smoothstep(-.3, .9, dot(n, key)), rim = pow(1. - max(0., dot(n, eye)), 2.), shine = pow(max(0., dot(n, normalize(key + eye))), 40.);
	vec3 c; float k, crest = 0.; // crest: its normals turn over there, so that they tell nothing about the outline
	// Taken round the ring, so that the net closes without a seam.
	vec2 ring = vec2(cos(a), sin(a));
	if (kind < 1.5) {
		bool wave = kind > .5; float y = net.x * 2. - 1.;
		vec2 q = wave ? vec2(y * 2.6, v * 2.2 - t * .9) : ring * 1.7 * (1. + v * .4) + vec2(own * 30., 0.);
		float n1 = clouds(q + vec2(0., wave ? 0. : v * .8 - t * .9)), n2 = mist(q * 2.3 + vec2(t * .7, v * 1.6 - t));
		float edge = wave ? v + .22 * (n1 - .5) : v + .30 * (n1 - .5), foam = wave ? smoothstep(.46, .74, edge) : smoothstep(.66, .92, edge);
		foam = clamp(foam * (.70 + .5 * n2), 0., 1.); if (wave) foam = max(foam, smoothstep(.43, .57, v + .08 * (n1 - .5)) * smoothstep(.15, -.05, ahead)); crest = wave ? smoothstep(.40, .55, v) : 0.;
		vec3 deep = ink.rgb * .34, clear = ink.rgb * 1.05;
		c = mix(deep, clear, clamp(sun * .7 + v * .35, 0., 1.)) + ink.rgb * rim * .5; c += ink.rgb * .35 * smoothstep(.56, .70, n2) * smoothstep(.86, .70, n2); // light that plays in it
		c = mix(c, mix(ink.rgb + .35, vec3(1.), .8) * mix(.72, 1.08, sun), foam); c += shine * .8;
		k = mix(.30, .74, rim) + foam * .55;
		// Rounded off at the top, thin at its foot; late, holes open from the top down.
		float open_ = smoothstep(.30, .95, u) * (.35 + .75 * v);
		k *= wave ? smoothstep(0., .42, v) * smoothstep(1., .62, abs(y)) * (1. - smoothstep(.78, 1., v)) : smoothstep(0., .20, v) * (1. - smoothstep(.90, 1., v)) * smoothstep(open_ - .12, open_ + .16, .12 + n1 * .9);
		k *= 1. - smoothstep(.62, 1., u);
		// From behind, the head that curls over the far side doesn't show through.
		if (wave) k *= mix(1., smoothstep(-.05, .15, ahead), smoothstep(.575, .6, v));
	}
	else {
		float n1 = clouds(ring * 1.9 + vec2(own * 30., v * 2.2 - t * 3.2)), n2 = clouds(ring * 3.4 + vec2(0., v * 4. - t * 5.)), heat = 1.22 - v * .85 - u * .75 + (n1 - .5) * 1.1;
		c = mix(vec3(.05, .012, .01), ink.rgb * .95, smoothstep(.12, .42, heat)); c = mix(c, vec3(1., .56, .13) * 1.25, smoothstep(.42, .75, heat)); c = mix(c, vec3(1., .90, .55) * 1.35, smoothstep(.78, 1.12, heat)); c *= mix(.72, 1.1, sun);
		k = smoothstep(1.02, .62, v + .7 * (n2 - .45) + .3 * u) * smoothstep(0., .10, v) * (1. - smoothstep(.55, 1., u));
	}
	k = clamp(k * ink.a * (kind > 1.5 ? 1. : mix(smoothstep(0., .22, dot(n, eye)), 1., crest)), 0., 1.); // its outline is soft
	ALBEDO = c * k; ALPHA = k;
}
