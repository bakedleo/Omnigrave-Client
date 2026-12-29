// Light drawn on the cloth or standing over it: rings, circles of signs, cracks, slashes, beams. One square each, told apart by its kind.
shader_type spatial;
render_mode unshaded, blend_premul_alpha, depth_draw_never, cull_disabled, shadows_disabled, skip_vertex_transform, fog_disabled;
#include "square.gdshaderinc"


// A circle of signs: two rings, letters between them, a star of n points, small circles at its tips.
float circle_of_signs(vec2 p, float n, float t, float seen, out float lead) {
	float r = length(p), a = 0.;
	vec2 q = turned(t * .35) * p, s = turned(-t * .55) * p;
	float w = atan(q.y, q.x) / 6.28318 + .5;
	float drawn = smoothstep(0., .02, seen * 1.04 - w);
	lead = smoothstep(.10, 0., abs(seen * 1.04 - w)) * step(seen, .98);
	a += (line(r - .95, .008) + line(r - .915, .004) + line(r - .73, .006)) * drawn;
	// Letters: a few strokes in each cell, picked by chance.
	const float N = 30.;
	float cell = floor(w * N), c0 = hash(vec2(cell, 3.)), c1 = hash(vec2(cell, 7.)), c2 = hash(vec2(cell, 11.));
	vec2 g = vec2((fract(w * N) - .5) * 6.28318 * .82 / N, r - .822);
	float d = min(seg(g, vec2(-.03, -.045), vec2(-.03 + .06 * step(.5, c0), .045)), seg(g, vec2(-.03, mix(-.045, .045, c1)), vec2(.03, mix(.045, -.045, c2))));
	d = min(d, seg(g, vec2(.03, -.045 + .09 * step(.4, c2)), vec2(.03, 0.)));
	a += line(d, .0055) * drawn * step(.12, c1) * .9;
	// The star.
	float k = n < 5.5 ? 2. : n < 7.5 ? floor(n / 2.) : 3., inner = .73 * cos(3.14159 * k / n), star = 9.;
	for (float i = 0.; i < n; i++) { float b = 6.28318 * i / n; star = min(star, abs(dot(s, vec2(cos(b), sin(b))) - inner)); }
	float open = smoothstep(.35, .8, seen);
	a += line(star, .006) * step(r, .73) * open;
	float f = 6.28318 / n, tw = atan(s.y, s.x) - 3.14159 * k / n; tw = mod(tw + f * .5, f) - f * .5;
	float tip = length(vec2(cos(tw), sin(tw)) * r - vec2(.73, 0.));
	a = max(a * smoothstep(.05, .06, tip), (line(tip - .055, .007) + smoothstep(.03, .01, tip)) * open);
	a += line(r - inner * .92, .004) * open * .8;
	return a;
}

void fragment() {
	vec2 p = at;
	float kind = more.x, u = more.y, own = more.z, t = more.w, r = length(p), a = 0., hot = 0., add = 1.;
	vec3 c = ink.rgb;
	if (kind < .5) { // a wave that runs outward
		float R = .06 + .9 * quick(u), w = mix(.13, .018, quick(u * 1.4)), n = .7 + .3 * mist(vec2(atan(p.y, p.x) * 5., own * 9. + t * 3.));
		a = exp(-pow((r - R) / w, 2.)) * n + .13 * smoothstep(R - .4, R, r) * step(r, R) * (1. - u);
		a *= pow(1. - u, 1.4); hot = .6 * exp(-pow((r - R) / (w * .4), 2.)) * (1. - u);
	}
	else if (kind < 1.5) { // a circle of signs
		float lead, seen = quick(u * 2.6), go = smoothstep(.72, 1., u), s = mix(.82, 1., quick(u * 3.)) + go * .12;
		vec2 q = p / s;
		a = circle_of_signs(q, own, t, seen, lead);
		float halo = (exp(-abs(length(q) - .84) * 9.) * .20 + .07 * smoothstep(1., .2, length(q))) * smoothstep(1., .93, r);
		hot = clamp(lead * step(.3, a) + go * .5, 0., 1.);
		a = (min(a, 1.) * (.85 + lead) + halo * seen) * (1. - go) * smoothstep(0., .05, u);
	}
	else if (kind < 2.5) { a = pow(max(0., 1. - r), 2.) * stay(u, .14, .2); hot = smoothstep(.35, 0., r) * .4 * (1. - u); } // light that falls on the cloth
	else if (kind < 3.5) { // a hole that swallows
		float open = stay(u, .22, .62), R = .92 * open, w = atan(p.y, p.x);
		float s = r / max(R, .001), arms = .5 + .5 * sin(w * 3. + log(max(s, .02)) * 5.5 + t * 11.), n = clouds(vec2(w * 1.9, log(max(s, .02)) * 2. + t * 3.));
		float disc = smoothstep(1., .55, s);
		float light = disc * pow(arms, 2.2) * smoothstep(.16, .6, s) * (.5 + n) + exp(-pow((s - .82) / .09, 2.)) * .8;
		a = light * smoothstep(1.08, .9, s) * open; hot = pow(arms, 8.) * .5;
		ALPHA = clamp(disc * .88 * open * smoothstep(8.9, 8.2, abs(lies.x)), 0., 1.);
		add = -1.;
	}
	else if (kind < 4.5) { // cracks that glow and cool
		float w = atan(p.y, p.x) / 6.28318 * 11., id = floor(w), best = 9.;
		for (float i = -1.; i < 1.5; i++) {
			float j = mod(id + i + 11., 11.), c0 = hash(vec2(j, own * 77.)), far = (.35 + .62 * c0) * quick(u * 7.);
			float bend = (mist(vec2(r * 9., j * 5. + own * 50.)) - .5) * .9 + (mist(vec2(r * 25., j * 9.)) - .5) * .35;
			float d = abs(w - (id + i + .5 + (c0 - .5) * .7) - bend) * r * .571, wide = .024 * (1. - smoothstep(0., far, r));
			if (r < far) best = min(best, d / max(wide, .001));
		}
		float cool = quick(u * 1.2);
		a = smoothstep(1.3, .6, best) + .22 * exp(-best * .35); a *= 1. - smoothstep(.55, 1., u); hot = (1. - cool) * smoothstep(1., .2, best);
		c = mix(c, c * vec3(.75, .4, .3), cool);
		a += .5 * exp(-r * 6.) * (1. - cool);
	}
	else if (kind < 5.5) { // the outline of a card that widens
		vec2 h = reach - .9;
		float d = box(p * reach, h, .06), R = .02 + .78 * quick(u), w = mix(.09, .02, u);
		a = (exp(-pow((d - R) / w, 2.)) + .3 * step(0., d) * smoothstep(R - .5, R, d) * step(d, R)) * pow(1. - u, 1.3); hot = (1. - u) * .5 * exp(-pow((d - R) / (w * .5), 2.));
	}
	else if (kind < 6.5) { // the room round it falls into shade, for a moment
		a = 0.; add = 0.;
		vec2 q = lies;
		ALPHA = ink.a * smoothstep(.1, .42, length(p * vec2(1., reach.y / reach.x))) * stay(u, .18, .6) * smoothstep(8.2, 7.4, abs(q.x)) * smoothstep(5.4, 4.8, abs(q.y));
		add = -1.;
	}
	else if (kind < 7.5) { // the cut of a blade
		float x = p.x, bow = .42 * (1. - x * x) - .24, th = .17 * pow(max(0., 1. - x * x), 1.2), y = p.y - bow, head = mix(-1.1, 1.5, quick(u * 2.4));
		float body = smoothstep(th, th * .15, abs(y) + max(0., y) * 1.6) * step(abs(x), 1.) * smoothstep(.0, .08, head - x);
		float left = exp(-max(0., head - x) * 2.6 * u * 2.) * (1. - smoothstep(.45, 1., u));
		a = body * left + .3 * exp(-abs(y) * 9.) * left * step(x, head) * smoothstep(1., .6, abs(x)); hot = smoothstep(th * .7, 0., abs(y)) * (1. - u * .8);
	}
	else if (kind < 8.5) { // light that sweeps over the whole table to one side
		float y = p.y * (own > 1.5 ? -1. : 1.), front = mix(-1.25, 1.15, soft(u * 1.15)), d = front - y;
		float n = .75 + .25 * mist(vec2(p.x * 9., t * 2.)), style = floor(own / 10.) - 1.;
		if (style > -.5) { // the line in the manner of the arena: x along it, v before (+) and behind (-) it, both in the table's measure
			y = p.y * (mod(own, 10.) > 1.5 ? -1. : 1.); d = front - y;
			float x = p.x * reach.x, v = -d * reach.y, f = fwidth(v) + .01, line = 0., glow = exp(-abs(v) * 2.2) * .30 + step(0., d) * exp(-d * 5.) * .16; vec3 pale = mix(ink.rgb, vec3(1.), .6);
			if (style < .5) { // moonlight on water: threads that swing round each other, small moons in between
				float a1 = .22 * sin(x * 1.3 + t * 3.), k = fract(x / 2.4) - .5; vec2 m = vec2(k * 2.4, v); float ph = hash(vec2(floor(x / 2.4), 3.)) * .3 - .15;
				line = smoothstep(.05 + f, .0, abs(v - a1)) + .7 * smoothstep(.04 + f, .0, abs(v + a1)) + smoothstep(f, -f, length(m) - .20) * smoothstep(-f, f, length(m - vec2(.10 + ph, .05)) - .17) * 1.2;
			}
			else if (style < 1.5) { // a crack that runs through hot stone, side cracks behind it
				float a1 = (mist(vec2(x * 1.1, 2.)) - .5) * .9 + (mist(vec2(x * 3.7, 7.)) - .5) * .35, z = v - a1, side = 1. - abs(2. * clouds(vec2(x, y * reach.y) * .9) - 1.);
				line = smoothstep(.13, .0, abs(z)) * 1.3 + smoothstep(.93, .99, side) * step(z, 0.) * exp(z * 1.1); pale = vec3(1., .88, .5);
			}
			else if (style < 2.5) { // a garland with lanterns
				float k = fract(x / 1.5) - .5, sag = v + .20 - k * k * .9; vec2 m = vec2(k * 1.5, v + .42); float lamp = length(m * vec2(1., .82));
				line = smoothstep(.035 + f, .0, abs(sag)) * .8 + smoothstep(.17 + f, .17 - f, lamp) * 1.1; glow += exp(-lamp * 4.) * .55;
			}
			else if (style < 3.5) { // the lace a wave leaves on the sand
				float a1 = .20 * sin(x * .9 + t * 2.) + (clouds(vec2(x * .7, t * .6)) - .5) * .7, z = v - a1, lace = 1. - abs(2. * mist(vec2(x, y * reach.y) * 1.7) - 1.);
				line = smoothstep(.10 + f, 0., abs(z)) + smoothstep(.84, .95, lace) * step(z, 0.) * exp(z * .9) * .75;
			}
			else if (style < 4.5) { // a course on the chart: dashes, a compass star every so often
				float k = fract(x / 3.) - .5; vec2 m = vec2(k * 3., v); float star = length(m) - .30 * pow(abs(cos(2. * atan(m.y, m.x))), 6.) - .05;
				line = smoothstep(.05 + f, .05 - f, abs(v)) * smoothstep(.30, .26, abs(fract(x * 2.) - .5)) * step(.42, length(m)) + smoothstep(f, -f, star) + smoothstep(.02 + f, 0., abs(length(m) - .34)) * .7;
			}
			else if (style < 5.5) { // a constellation: stars at different heights joined by lines
				float g = x / 1.3, i = floor(g), k = g - i, h0 = hash(vec2(i, 5.)) - .5, h1 = hash(vec2(i + 1., 5.)) - .5, way = v - mix(h0, h1, k); vec2 m = vec2((k < .5 ? k : k - 1.) * 1.3, v - (k < .5 ? h0 : h1)); float l = length(m);
				line = smoothstep(.022 + f, 0., abs(way)) * .7 + smoothstep(.09 + f, .02, l) * 1.4 + exp(-abs(m.x) * 9. - abs(m.y) * 60.) + exp(-abs(m.y) * 9. - abs(m.x) * 60.);
			}
			else if (style < 6.5) { // runes between two lines
				float i = floor(x / .62), k = (fract(x / .62) - .5) * .62; float r1 = hash(vec2(i, 1.)), r2 = hash(vec2(i, 2.)), r3 = hash(vec2(i, 4.)); vec2 m = vec2(k, v);
				float rune = seg(m, vec2(0., -.17), vec2(0., .17)); rune = min(rune, seg(m, vec2(0., .17), vec2(r1 > .5 ? .13 : -.13, .17 * (r2 * 2. - 1.)))); rune = min(rune, seg(m, vec2(0., -.17 * r3), vec2(r2 > .5 ? .13 : -.13, .17 - .3 * r1)));
				line = smoothstep(.022 + f, .0, rune) * 1.1 + smoothstep(.022 + f, 0., abs(abs(v) - .30)) * .9; pale = mix(ink.rgb, vec3(1., .9, .66), .7);
			}
			else { // ale with froth on it
				float a1 = .16 * sin(x * 1.1 + t * 2.4) + (clouds(vec2(x * .8, t * .7)) - .5) * .6, z = v - a1; vec2 c1 = vec2(x, y * reach.y) * 2.2, e = floor(c1); vec2 m = fract(c1) - .5 - (vec2(hash(e + 4.), hash(e + 8.)) - .5) * .4; float b = .08 + .20 * hash(e);
				line = smoothstep(.16 + f, .04, abs(z + .08)) + smoothstep(.05 + f, 0., abs(length(m) - b)) * step(z, 0.) * exp(z * .8) * .6 * step(.45, hash(e + 2.)); pale = vec3(1., .94, .80);
			}
			float on = (1. - smoothstep(.78, 1., u)) * smoothstep(1., .8, abs(p.x)) * smoothstep(0., .06, u);
			a = (line + glow) * on; hot = clamp(line, 0., 1.) * .55; c = mix(c, pale, clamp(line, 0., 1.) * .7);
		}
		else {
		a = (exp(-pow(d / .035, 2.)) * .8 + step(0., d) * exp(-d * 5.) * .34) * n * (1. - smoothstep(.7, 1., u)) * smoothstep(1., .7, abs(p.x)); hot = exp(-pow(d / .02, 2.)) * .4;
		}
	}
	else if (kind < 9.5) { // fire along a player's edge; own > 0: it soothes instead
		float y = p.y * .5 + .5, x = p.x * reach.x;
		if (own < .5) {
			float n = clouds(vec2(x * 2.1 + mist(vec2(x, t)) * .8, y * 1.6 - t * 2.6)) * .7 + mist(vec2(x * 5.5, y * 3. - t * 5.)) * .3, h = (1. - y) * stay(u, .12, .2) - (1. - n) * .75;
			a = smoothstep(.0, .5, h) * .75; hot = smoothstep(.3, .8, h) * .6;
			c = mix(c, vec3(1., .55, .2), hot); hot *= .35;
		} else {
			float n = pow(mist(vec2(x * 2.6 + 3., 0.)), 3.) * 1.6 + .25;
			a = n * pow(1. - y, 1.3) * stay(u, .25, .35) * (.8 + .2 * sin(x * 3. + t * 5.)); hot = .25 * n;
		}
		a *= smoothstep(1., .75, abs(p.x)) * smoothstep(0., .16, y);
	}
	else if (kind < 10.5) { // rays
		float w = atan(p.y, p.x), n = pow(mist(vec2(w * 5. + t * .5, own * 9.)), 2.) + .8 * pow(mist(vec2(w * 11. - t * .7, 4.)), 3.);
		a = n * 1.5 * pow(max(0., 1. - r), 1.3) * smoothstep(.04, .22, r) * stay(u, .2, .5); hot = .3 * (1. - r);
	}
	else if (kind < 11.5) { // struck out: a seal that is stamped and bursts
		float go = smoothstep(.5, 1., u), s = 1. + .7 * (1. - quick(u * 5.)), id = hash(floor(p * 3.5 + own * 9.));
		vec2 q = (p - normalize(p + .001) * go * (.15 + .5 * id)) * s * (1. + go * .2);
		float d = length(q), ring = line(d - .8, .05) + line(d - .92, .012), bar = 0.;
		for (float i = 0.; i < 2.; i++) { vec2 e = turned(i < .5 ? .785 : -.785) * q; bar = max(bar, max(smoothstep(.075, .05, abs(e.y)) * smoothstep(quick(u * 6. - i * .8) * 1.65 - .8, quick(u * 6. - i * .8) * 1.65 - .84, e.x), 0.) * step(abs(e.x), .8)); }
		a = max(ring, bar) * (1. - go) * step(go, id + .35); hot = 1. - smoothstep(0., .25, u); a += .16 * exp(-abs(d - .8) * 8.) * (1. - go); add = .7;
	}
	else if (kind < 12.5) { // rings on water
		for (float i = 0.; i < 3.; i++) { float v = u * 1.5 - i * .22, R = .95 * quick(v); a += exp(-pow((r - R) / mix(.05, .015, clamp(v, 0., 1.)), 2.)) * step(0., v) * max(0., 1. - v) * (1. - i * .25); }
		hot = a * .3;
	}
	else if (kind < 21.5) { // a beam
		float y = p.y * .5 + .5, w = mix(1., .25, soft(u)), x = p.x / w, n = mist(vec2(x * 9. + own * 40., y * 2.5 - t * 7.));
		a = (exp(-x * x * 7.) * .55 + exp(-x * x * 60.) * .9 + smoothstep(.62, 1., n) * exp(-x * x * 3.) * .8) * pow(1. - y, 1.25) * smoothstep(0., .02, y) * stay(u, .12, .4) * step(abs(x), 1.4);
		a *= smoothstep(1., .8, abs(p.x)); hot = exp(-x * x * 40.) * (1. - y);
	}
	else if (kind < 30.5) { // a flash
		vec2 q = abs(p);
		float e = pow(1. - u, 2.) * smoothstep(0., .08, u);
		a = (exp(-r * 7.) * 1.2 + exp(-q.y * 46. - q.x * 3.2) * .9 + exp(-q.x * 46. - q.y * 5.) * .5) * e * smoothstep(1., .6, r); hot = exp(-r * 9.) + exp(-q.y * 90.) * .4;
	}
	else { // the signs of great moments
		float come = quick(u * 4.), over = 1. + .35 * sin(3.14159 * clamp(u * 4., 0., 1.)) * (1. - clamp(u * 3., 0., 1.)), go = smoothstep(.74, 1., u);
		vec2 q = p * 1.25 / (max(.05, come) * over * (1. + .15 * go));
		float d = 9., shine = 0.;
		if (kind < 40.5) { // forge: a key
			q = turned((1. - come) * .6) * q; q.y -= .1;
			vec2 b = q - vec2(0., .5), m = vec2(abs(b.x), b.y);
			d = abs(length(b) - .24) - .065;
			d = min(d, min(length(m - vec2(.34, 0.)), length(m - vec2(0., .34))) - .085); d = max(d, .07 - length(b) + .10);
			d = min(d, max(box(q - vec2(0., -.28), vec2(.075, .62), .03), -.0));
			d = min(d, box(q - vec2(.2, -.5), vec2(.17, .06), .02)); d = min(d, box(q - vec2(.16, -.76), vec2(.13, .06), .02));
		}
		else if (kind < 41.5) { // awaken: a crown over an open eye
			vec2 m = vec2(abs(q.x), q.y + .05);
			float top = m.x < .42 ? mix(.72, .14, m.x / .42) : mix(.14, .5, (m.x - .42) / .42);
			d = max(max(m.y - top, -m.y - .28), m.x - .84 + .1 * m.y) * .72;
			d = min(d, box(q - vec2(0., -.5), vec2(.8, .07), .02));
			vec2 e = q - vec2(0., -.1); float eye = max(length(e - vec2(0., .32)), length(e + vec2(0., .32))) - .47;
			d = max(d, -eye); d = min(d, length(e) - .085);
		}
		else { // finish: one stroke of a blade
			q = turned(-.72) * q; q.y += .22 * q.x * q.x - .05;
			float th = .2 * (1. - q.x * q.x * 1.1), head = quick(u * 5.) * 2.4 - 1.2;
			d = max(max(abs(q.y) - th, q.x - head), abs(q.x) - .95) * .8; shine = smoothstep(th * .5, 0., abs(q.y));
		}
		float f = fwidth(d), body = smoothstep(f, -f, d), rim = smoothstep(.04 + f, .04 - f, d) - body;
		float glint = smoothstep(.12, .0, abs(q.x * .8 + q.y * .5 - mix(-1.4, 1.8, clamp(u * 2.4 - .35, 0., 1.))));
		a = 1. - go; add = -1.;
		vec3 face = mix(c * .78, mix(c, vec3(1.), .45), smoothstep(-.7, .7, q.y)) + glint * .7 + shine * .6;
		float glow = exp(-max(d, 0.) * 9.) * .5;
		ALBEDO = (face * body + c * glow * (1. - body - rim)) * a * ink.a;
		ALPHA = (body + rim * .8) * a * ink.a;
	}
	float on = kind < 19.5 ? smoothstep(9.1, 8.3, abs(lies.x)) * smoothstep(6.3, 5.0, abs(lies.y)) : 1.;
	if (kind < 5.5 || kind > 9.5 && kind < 19.5 || kind > 21.5) on *= smoothstep(1., .94, max(abs(p.x), abs(p.y))); // nothing reaches the rim of its square
	if (kind < 39.5) {
		a = max(0., a) * ink.a * on;
		ALBEDO = mix(c, vec3(1.), clamp(hot, 0., 1.) * .85) * a;
		if (add >= 0.) ALPHA = clamp(a * (1. - add), 0., 1.) ; else ALPHA *= on;
	}
}
