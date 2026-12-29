// Everything small that flies. Each one is written once and then finds its way by itself: where it is follows from its age alone.
shader_type spatial;
render_mode unshaded, blend_premul_alpha, depth_draw_never, cull_disabled, shadows_disabled, skip_vertex_transform, fog_disabled;
#include "common.gdshaderinc"

varying flat vec4 ink;
varying flat vec4 more; // kind, light, age 0 to 1, chance
varying vec2 at;

void vertex() {
	// The instance's place is where it starts; its three axes are speed, (size, length, spin) and (pull, drag, way of moving), in the arena's axes.
	vec3 from = MODEL_MATRIX[3].xyz, v = MODEL_MATRIX[0].xyz;
	vec3 a = MODEL_MATRIX[1].xyz, b = MODEL_MATRIX[2].xyz;
	float size = a.x, longer = -a.z, spin = a.y, pull = b.x, drag = -b.z, way = b.y;
	float t = now - INSTANCE_CUSTOM.x, life = INSTANCE_CUSTOM.y, u = t / life, chance = fract(INSTANCE_CUSTOM.w);
	float kind = floor(INSTANCE_CUSTOM.z), light = fract(INSTANCE_CUSTOM.z) * 1.2;
	at = VERTEX.xy * 2.;
	ink = COLOR; more = vec4(kind, min(light, 1.), u, chance);
	if (u < 0. || u >= 1.) VERTEX = vec3(0.);
	else {
		vec3 p, go;
		if (way < .5) {
			// Thrown: slowed by the air, pulled down or up, never under the table.
			float e = exp(-drag * t), k = (1. - e) / drag;
			p = from + v * k; p.y += pull * (t - k) / drag;
			go = v * e; go.y += pull * k;
			p.xz += vec2(sin(t * 4.6 + chance * 40.), cos(t * 3.7 + chance * 90.)) * .07 * (kind == 3. || kind == 4. || kind == 11. ? 1. : .25) * t;
			if (p.y < .045) { p.y = .045; go.y = 0.; }
		}
		else if (way < 1.5) {
			// Gathers: in a spiral to the place `v` away.
			float k = u * u * (1.6 - .6 * u), turn = pull * k;
			vec3 o = -v * (1. - k);
			vec3 c = vec3(cos(turn) * o.x - sin(turn) * o.z, o.y, sin(turn) * o.x + cos(turn) * o.z);
			p = from + v + c;
			go = -c * 3. + vec3(-c.z, 0., c.x) * pull * .8;
		}
		else {
			// Travels to the place `v` away, over a bow `pull` high, a little beside the others.
			float k = u * u * (3. - 2. * u), bow = sin(3.14159 * k);
			vec3 side = normalize(vec3(-v.z, 0., v.x) + vec3(.0001));
			p = from + v * k + vec3(0., pull * bow, 0.) + side * (chance - .5) * drag * bow;
			go = v * (6. * u * (1. - u)) / life + vec3(0., pull * cos(3.14159 * k) * 3.14, 0.);
		}
		vec3 eye = (VIEW_MATRIX * vec4(p, 1.)).xyz, dir = mat3(VIEW_MATRIX) * go;
		float beat = kind == 1. ? sin(3.14159 * min(1., u * 1.1 + .1)) * (.75 + .25 * sin(t * 26. + chance * 40.)) : kind == 9. ? .5 + 1.1 * sqrt(u) : kind == 13. ? .45 + .85 * sqrt(u) : min(1., u * 9. + .4) * (1. - .35 * u);
		vec2 q = at * size * beat * .5;
		if (longer > 0.) {
			vec2 d = dir.xy; float l = length(d);
			d = l > .001 ? d / l : vec2(0., 1.);
			q = vec2(q.x, q.y * (1. + longer * min(l, 14.)));
			q = vec2(d.y * q.x + d.x * q.y, -d.x * q.x + d.y * q.y);
		}
		else {
			if (kind == 3. || kind == 4. || kind == 6. || kind == 5. || kind == 11.) q.x *= .3 + .7 * abs(cos(t * 6. + chance * 30.));
			q = turned(kind == 1. ? chance * .8 : chance * 6.28 + spin * t) * q;
		}
		VERTEX = nearer(eye + vec3(q, 0.), size * (kind == 9. || kind == 13. ? .75 : .5) * max(1., beat));
	}
}

float seg(vec2 p, vec2 a, vec2 b) { vec2 d = b - a, q = p - a; return length(q - d * clamp(dot(q, d) / dot(d, d), 0., 1.)); }

void fragment() {
	vec2 p = at;
	float r = length(p), kind = more.x, u = more.z, a = 0., hot = 0., tone = 1.; vec3 smoke = vec3(0.); bool burns = false;
	if (kind < .5) { a = pow(max(0., 1. - r), 2.2); hot = smoothstep(.4, 0., r) * .8; }                                     // glow
	else if (kind < 1.5) {                                                                                                  // star
		vec2 q = abs(p);
		a = clamp(.035 / (q.x * q.y * 14. + .035) * (1. - r) + pow(max(0., 1. - r), 5.), 0., 1.); hot = smoothstep(.35, 0., r);
	}
	else if (kind < 2.5) { a = pow(max(0., 1. - abs(p.x)), 2.) * smoothstep(1., .2, abs(p.y)); hot = smoothstep(.5, 0., abs(p.x)) * .9; } // streak
	else if (kind < 3.5) {                                                                                                  // petal
		float w = .62 * sqrt(max(0., 1. - p.y * p.y)) * (.78 - .34 * p.y);
		a = smoothstep(.0, .08, w - abs(p.x)); tone = .82 + .2 * smoothstep(.0, .5, abs(p.x)) + .12 * p.y;
	}
	else if (kind < 4.5) {                                                                                                  // leaf
		float w = .5 * (1. - p.y * p.y);
		a = smoothstep(.0, .07, w - abs(p.x)); tone = .7 + .35 * smoothstep(.02, .12, abs(p.x)) - .1 * step(p.x, 0.);
	}
	else if (kind < 5.5) {                                                                                                  // splinter
		float d = max(max(dot(p, vec2(.9, .42)) - .5, dot(p, vec2(-.78, .62)) - .55), max(dot(p, vec2(.35, -.93)) - .62, dot(p, vec2(-.95, -.3)) - .38));
		a = smoothstep(.04, -.04, d); tone = .62 + .5 * step(p.y * .6 + p.x, .1);
	}
	else if (kind < 6.5) { a = smoothstep(.98, .9, r); tone = .75 + .35 * smoothstep(.62, .7, r) + .3 * smoothstep(.3, .25, abs(p.x) + abs(p.y)); } // coin
	else if (kind < 7.5) {                                                                                                  // drop
		float w = .55 * sqrt(max(0., 1. - pow(p.y * .55 + .45, 2.))) * smoothstep(1.02, -.3, p.y);
		a = smoothstep(.0, .1, w - abs(p.x)) * .85; hot = .6 * smoothstep(.22, .05, length(p - vec2(-.12, -.35)));
	}
	else if (kind < 8.5) { a = .12 * step(r, .9) + .8 * smoothstep(.16, .02, abs(r - .84)); a = max(a, smoothstep(.2, .1, length(p - vec2(-.34, .36)))); hot = .5; } // bubble
	else if (kind < 9.5) {                                                                                                  // smoke
		float n = clouds(p * 1.5 + more.w * 31. + vec2(0., u)), full = sqrt(max(0., 1. - r * r)); vec3 round_ = normalize(vec3(p + (n - .5) * 1.4, full + .25));
		a = smoothstep(1., .15, r + (n - .5) * .8) * smoothstep(1., .75, r) * .55 * smoothstep(0., .15, u); tone = .55 + .75 * smoothstep(-.4, .9, dot(round_, vec3(-.45, .65, .6)));
	}
	else if (kind > 10.5 && kind < 11.5) {                                                                                  // a page of a book
		vec2 q = abs(p); a = smoothstep(.02, -.02, max(q.x - .66, q.y - .9));
		tone = .86 + .14 * p.y - .42 * smoothstep(.05, .02, abs(fract(p.y * 4.5) - .5) - .06) * step(q.x, .46) * step(q.y, .72) - .3 * smoothstep(.58, .66, q.x);
	}
	else if (kind > 11.5 && kind < 12.5) {                                                                                                 // a cannon's ball
		a = smoothstep(.98, .92, r); tone = .55 + 1.6 * smoothstep(.75, .0, length(p - vec2(-.32, .38))) + .5 * smoothstep(.75, 1., r) * smoothstep(.2, -1., p.y);
	}
	else if (kind > 12.5) {                                                                                                 // fire that turns into smoke
		float n = clouds(p * 1.35 + more.w * 37. + vec2(0., -u * 1.4)), n2 = clouds(p * 3.1 + more.w * 17. - u), full = sqrt(max(0., 1. - r * r)); vec3 round_ = normalize(vec3(p + (n2 - .5) * 1.7, full + .2));
		float lum = smoothstep(-.35, .95, dot(round_, vec3(-.45, .65, .6))), heat = 1.35 - u * 3.1 - r * .75 + (n - .5) * 2.1;
		vec3 fire = mix(ink.rgb * vec3(.75, .42, .35), mix(ink.rgb * 1.25, vec3(1., .88, .52) * 1.3, smoothstep(.62, 1.15, heat)), smoothstep(.22, .62, heat));
		smoke = mix(mix(vec3(.018, .016, .020), vec3(.20, .18, .19), lum), fire, smoothstep(.08, .34, heat));
		a = smoothstep(1., .30, r + (n - .5) * 1.1) * smoothstep(1., .75, r) * mix(.62, .95, smoothstep(.1, .6, heat)); burns = true;
	}
	else {                                                                                                                  // ice, a crystal
		float s = 3.14159 / 3., w = atan(p.y, p.x); w = abs(mod(w + s * .5, s) - s * .5);
		vec2 q = vec2(cos(w), sin(w)) * r;
		a = smoothstep(.09, .03, q.y) * step(r, .95); a = max(a, smoothstep(.09, .03, seg(q, vec2(.5, 0.), vec2(.72, .22)))); hot = .4;
	}
	float gone = kind > 12.5 ? smoothstep(1., .35, u) : kind > 8.5 && kind < 9.5 ? (1. - u) * (1. - u) : min(1., (1. - u) * 2.6);
	a *= gone * ink.a;
	vec3 c = ink.rgb * tone;
	c = mix(c, vec3(1.) * max(max(c.r, c.g), max(c.b, .8)), hot * more.y);
	ALBEDO = c * a * (1. + more.y * .5);
	ALPHA = a * (1. - more.y);
	if (burns) { ALBEDO = smoke * a; ALPHA = a; }
}
