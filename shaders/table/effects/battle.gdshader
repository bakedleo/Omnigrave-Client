// What an arena adds to a fight: moonlight, lava, fireworks, water, powder smoke, a comet's burst, spellwork, tankards. One square each, told apart by its kind.
shader_type spatial;
render_mode unshaded, blend_premul_alpha, depth_draw_never, cull_disabled, shadows_disabled, skip_vertex_transform, fog_disabled;
#include "square.gdshaderinc"

float solid(float d) { float f = fwidth(d) + .002; return smoothstep(f, -f, d); }
// Lays a covering colour over what is there.
void over(inout vec3 c, inout float a, vec3 with, float k) { k = clamp(k, 0., 1.); c = mix(c, with, k); a = a + (1. - a) * k; }

// The nearest seam between plates, and a number for the plate.
vec2 plates(vec2 p) {
	vec2 i = floor(p), f = fract(p); float one = 9., two = 9., id = 0.;
	for (float y = -1.; y < 1.5; y++) for (float x = -1.; x < 1.5; x++) {
		vec2 g = vec2(x, y); float c = hash(i + g);
		vec2 o = g + .15 + .7 * vec2(c, fract(c * 57.3)) - f; float d = dot(o, o);
		if (d < one) { two = one; one = d; id = c; } else if (d < two) two = d;
	}
	return vec2(sqrt(two) - sqrt(one), id);
}

// A tankard: x, y in its own measure, its handle to the right.
void tankard(vec2 q, float full, inout vec3 c, inout float a) {
	float hoop = abs(length((q - vec2(.27, -.02)) * vec2(1., .8)) - .13) - .035;
	over(c, a, vec3(.11, .055, .02), solid(hoop - .022)); over(c, a, vec3(.42, .22, .08), solid(hoop));
	vec2 b = q; b.x /= 1. - .12 * (b.y + .3);
	float body = box(b, vec2(.24, .3), .04);
	float stave = abs(fract(b.x * 9. + .5) - .5);
	vec3 wood = mix(vec3(.30, .14, .05), vec3(.62, .34, .13), smoothstep(-.26, .12, b.x) * (1. - .5 * smoothstep(.05, .26, b.x)));
	wood *= mix(.55, 1., smoothstep(.0, .12, stave));
	float band = min(abs(b.y - .17), abs(b.y + .17)) - .035;
	wood = mix(wood, mix(vec3(.35, .27, .16), vec3(1., .85, .5), smoothstep(-.1, .02, b.x) * smoothstep(.12, .02, b.x)), smoothstep(.01, -.01, band));
	over(c, a, vec3(.10, .045, .015), solid(body - .025)); over(c, a, wood, solid(body));
	float foam = 9.;
	for (float i = 0.; i < 5.; i++) foam = min(foam, length(q - vec2((i - 2.) * .115, .32 + .03 * sin(i * 2.4))) - .095 - .02 * sin(i * 5.));
	foam = min(foam, box(q - vec2(-.13, .19), vec2(.045, .13), .045));
	over(c, a, vec3(.72, .60, .42), solid(foam - .02) * full); over(c, a, mix(vec3(.95, .86, .68), vec3(1.), smoothstep(.28, .42, q.y)), solid(foam) * full);
}

void fragment() {
	vec2 p = at;
	float kind = more.x, u = more.y, own = more.z, t = more.w, r = length(p), w = atan(p.y, p.x), a = 0., hot = 0., cover = 0.;
	vec3 c = ink.rgb; bool painted = false; // painted: c and cover are done, nothing shines through
	if (kind < .5) { // a moon's crescent that cuts
		float head = mix(-2.1, 2.3, quick(u * 2.8)), body = max(r - .92, .86 - length(p + vec2(.20, 0.)));
		float seen = smoothstep(0., .25, head - w) * mix(1., smoothstep(head - 3.6 * (1. - u), head, w), smoothstep(.2, .6, u)) * (1. - smoothstep(.55, 1., u));
		a = (solid(body) + exp(-max(body, 0.) * 13.) * .4) * seen; hot = smoothstep(-.02, -.10, body) * .9 + smoothstep(.3, 0., abs(head - w)) * .5;
		a += line(r - .955, .004) * seen * .6;
	}
	else if (kind < 1.5) { // molten rock that breaks open and cools
		float R = (.45 + .5 * quick(u * 4.)) * (.8 + .3 * mist(vec2(w * 2.2 + own * 40., own * 9.)));
		vec2 z = p * 3.4 + own * 31.; z += (vec2(mist(z * 2.3), mist(z * 2.3 + 9.)) - .5) * 1.1; vec2 v = plates(z);
		float inside = smoothstep(R, R - .12, r), cool = smoothstep(.1, .85, u), wide = mix(.24, .05, cool) * (1.25 - r / R) * (.4 + 1.2 * mist(p * 6. + own * 5.));
		float glow = smoothstep(wide + .06, wide * .3, v.x), go = 1. - smoothstep(.62, 1., u + .15 * v.y);
		vec3 rock = vec3(.035, .018, .02) * (.7 + v.y) + c * .10 * (1. - cool);
		c = mix(rock, mix(c, vec3(1., .62, .16), smoothstep(.6, 1., glow) * (1. - cool) * smoothstep(.9, .0, r)) * mix(1.5, .55, cool), glow);
		cover = inside * go * mix(.78, .92, glow); painted = true;
	}
	else if (kind < 2.5) { // a splash: a crown of water with foam on its rim
		float lobes = .10 * sin(w * 9. + own * 20.) + .16 * (mist(vec2(w * 3. + own * 70., own * 5.)) - .5), R = (.14 + .72 * quick(u * 1.5)) * (1. + lobes), th = mix(.20, .05, u);
		float bits = mist(vec2(w * 11. + own * 30., r * 9. - t * 4.)), d = abs(r - R + th * .5) - th * .5, foam = smoothstep(.045, .0, abs(r - R + (bits - .5) * .09)) * smoothstep(.2, .6, bits + .25 * (1. - u)) + .55 * smoothstep(.55, .8, mist(p * 11. + t * 2.)) * solid(d), go = 1. - smoothstep(.5, 1., u);
		float in_ = smoothstep(R, R - .3, r) * .34 * (.6 + .4 * sin((r * 17. - t * 11.)));
		a = (solid(d) * .55 + foam * .9 + in_) * go; hot = clamp(foam, 0., 1.) * .95; cover = .35;
	}
	else if (kind < 3.5) { // the mark of a shot: soot thrown out in spikes, embers at its rim
		float n = mist(vec2(w * 7. + own * 50., 1.)), spikes = .46 + .5 * pow(n, 1.6), R = spikes * quick(u * 6.), s = r / max(R, .01);
		float go = 1. - smoothstep(.45, 1., u), ember = smoothstep(.55, .95, s) * smoothstep(1.1, .9, s) * smoothstep(.45, .8, mist(p * 13. + own * 7.)) * (1. - smoothstep(.1, .7, u));
		c = mix(vec3(.012, .01, .012), ink.rgb * 1.6, ember); cover = smoothstep(1.05, .45, s) * go * mix(.72, 1., ember); painted = true;
	}
	else if (kind < 4.5) { // a target that is found: rings with marks, four corners that close in
		float close = quick(u * 2.4), go = 1. - smoothstep(.7, 1., u); vec2 q = turned((1. - close) * 1.6) * p;
		float s = mix(1.5, 1., close), d = length(q) * 1.; vec2 b = abs(q) * mix(.62, 1., close);
		float corner = min(box(b - vec2(.64, .80), vec2(.16, .018), .0), box(b - vec2(.79, .66), vec2(.018, .155), .0));
		vec2 z = turned(t * .9) * p; float v = atan(z.y, z.x);
		a = solid(corner) + line(d - .58, .007) + line(d - .50, .02) * step(.5, fract(v * 24. / 6.28318)) * .7 + line(d - .30, .006) * step(.25, fract(v * 4. / 6.28318));
		a += (line(p.x, .005) * step(.08, abs(p.y)) + line(p.y, .005) * step(.08, abs(p.x))) * step(d, .40) + line(d - .68 * (1. - fract(t * 1.8)), .010) * fract(t * 1.8) * .6;
		a = min(a, 1.) * go * smoothstep(0., .08, u) * (.8 + .2 * step(.5, fract(t * 9.) + step(.35, u))); hot = .25 + .4 * solid(corner); a += .06 * smoothstep(.6, .2, d) * go;
	}
	else if (kind < 5.5) { // what is spilt: a puddle with foam at its edge
		float R = (.28 + .52 * quick(u * 3.)) * (.75 + .5 * mist(vec2(w * 1.6 + own * 30., own * 7.)) + .10 * sin(w * 5. + own * 11.)), go = 1. - smoothstep(.55, 1., u), s = r / R;
		float in_ = solid(r - R), foam = in_ * smoothstep(.84, .95, s + .16 * (mist(p * 12. + own * 5.) - .5)), pearls = smoothstep(.72, .8, mist(p * 21. + vec2(0., t * .5))) * .5;
		c = mix(ink.rgb * (.55 + .5 * smoothstep(-.6, .6, p.y - p.x * .4)), vec3(1., .93, .78), clamp(foam + pearls * in_, 0., 1.)); cover = in_ * go * mix(.52, .85, foam); painted = true;
		float gleam = smoothstep(.10, .02, abs(length(p - vec2(.05, -.05)) - R * .55)) * smoothstep(.2, 1., p.y / max(r, .01)); c += gleam * .35;
	}
	else if (kind < 6.5) { // a whirl: arms of petals, leaves or water that turn inward
		float open = stay(u, .18, .5), turn = w * 1. + log(max(r, .02)) * 2.6 + t * 7., arms = .5 + .5 * sin(turn * 3.), n = mist(vec2(turn * 1.9, r * 7. - t * 2.));
		float bits = smoothstep(.52, .8, mist(vec2(turn * 5.3, r * 13. + own * 9.)));
		a = (pow(arms, 2.) * (.25 + .6 * n) + bits * pow(arms, .7) * .75) * smoothstep(.98, .6, r) * smoothstep(.04, .3, r) * open; hot = bits * .35 + .3 * pow(arms, 9.); cover = .3;
	}
	else if (kind < 7.5) { // a wave that rolls along its way (p.x) and breaks
		float at_ = mix(-1.1, .72, soft(u * 1.35)), edge = at_ - .20 * p.y * p.y + .07 * sin(p.y * 9. + own * 20.) + .10 * (mist(vec2(p.y * 6., t * 2.2)) - .5), d = edge - p.x, go = 1. - smoothstep(.6, 1., u);
		float foam = smoothstep(.0, .025, d) * smoothstep(.17, .03, d) + .75 * smoothstep(.55, .78, mist(vec2(p.x * 11. + t * 3., p.y * 13.))) * step(0., d) * exp(-d * 2.6), body = step(0., d) * exp(-d * 1.7);
		a = (body * .55 + foam) * go * smoothstep(1., .72, abs(p.y)) * smoothstep(-1., -.7, p.x); hot = clamp(foam, 0., 1.) * .95; cover = .4;
	}
	else if (kind < 20.5) { // a column thrown up: water; with own at .5 or above molten rock
		float y = p.y * .5 + .5, high = quick(u * 2.2) * (1. - .55 * smoothstep(.45, 1., u)), go = 1. - smoothstep(.6, 1., u), v = y / max(high, .02), wide = (.30 + .30 * pow(1. - min(v, 1.), 3.) + .22 * smoothstep(.5, 1., v)) * mix(1., .7, u);
		float n = clouds(vec2(p.x * 5. + own * 60., y * 3.2 - t * 5.)), d = abs(p.x) - wide * (.55 + .75 * n) * sqrt(smoothstep(1.15, .55, v + .5 * (n - .5)));
		float body = smoothstep(.05, -.06, d) * step(y, high * 1.1), core = smoothstep(.0, -.3, d);
		if (own < .5) { float foam = smoothstep(.5, .75, mist(vec2(p.x * 13., y * 9. - t * 9.))) + smoothstep(-.10, .02, d); a = body * (.5 + .45 * foam) * go; hot = clamp(foam, 0., 1.) * .85; cover = .5; }
		else {
			float lick = clouds(vec2(p.x * 3.4 + own * 60. + .25 * sin(y * 9. - t * 11.), y * 2.3 - t * 4.2)), side_ = abs(p.x) / (.62 * mix(1., .55, y)), heat = (1.25 - side_ * side_ - v * .95) + (lick - .5) * 1.9;
			body = smoothstep(.18, .42, heat) * smoothstep(0., .04, y); a = body * go; hot = 0.; c = mix(c * vec3(.75, .45, .4), mix(c * 1.15, vec3(1., .74, .28), smoothstep(.75, 1.25, heat)), smoothstep(.2, .7, heat)); cover = .55;
		}
	}
	else if (kind < 30.5) { // a firework: stars that run out from the middle, three colours, and crackle at the end
		vec2 q = p; q.y += .16 * u * u;
		float far = length(q), v = atan(q.y, q.x) / 6.28318 + .5 + own;
		for (float ring = 0.; ring < 2.; ring++) {
			float N = ring < .5 ? 22. : 13., x = v * N + ring * .4, id = mod(floor(x), N), k = hash(vec2(id, own * 91. + ring)), R = quick(u * 1.5) * (ring < .5 ? .80 + .14 * k : .42 + .12 * k), y = (fract(x) - .5) * 6.28318 / N * far, d = R - far;
			float tail = step(0., d) * exp(-d * mix(3.5, 9., u)), thin = exp(-y * y * 7000.), star = exp(-(y * y + d * d) * 3200.) * 1.8;
			float crackle = smoothstep(.45, .7, u) * step(.6, hash(floor(q * 26.) + floor(t * 24.))) * exp(-d * d * 60.) * exp(-y * y * 300.);
			vec3 hue = k < .34 ? ink.rgb : k < .67 ? ink.gbr * .9 + .1 : mix(ink.rgb, vec3(1., .8, .4), .7);
			float s = (thin * tail * .8 + star + crackle * 1.2); c = mix(c, hue, step(a, s)); a = max(a, s); hot = max(hot, star + crackle * .6);
		}
		a += exp(-far * 9.) * 1.4 * pow(1. - u, 4.); a *= 1. - smoothstep(.62, 1., u);
	}
	else if (kind < 31.5) { // the moon that rises behind a blow
		float s = quick(u * 3.), R = .52 * s, d = r - R, go = 1. - smoothstep(.55, 1., u), n = clouds(p / max(s, .1) * 4.2 + 3.), crater = smoothstep(.55, .75, n);
		c = mix(ink.rgb, vec3(1.), .55) * mix(1., .78, crater) * mix(.86, 1.05, smoothstep(-.5, .5, p.y + p.x)); cover = solid(d) * go * mix(.34, .62, smoothstep(R * .3, R, r));
		float halo = (exp(-max(d, 0.) * 6.) * .5 + line(d - .10, .004) * .5) * step(0., d) * smoothstep(1., .8, r) * go; c = c * cover + ink.rgb * halo; ALBEDO = c * ink.a; ALPHA = cover * ink.a; kind = 99.;
	}
	else if (kind < 32.5) { // a smith's hammer: it lands at .42 of its life
		float k = clamp(u / .42, 0., 1.), swing = mix(-1.75, 0., k * k * k) - .22 * sin(3.14159 * clamp((u - .42) / .3, 0., 1.)), go = 1. - smoothstep(.72, 1., u);
		vec2 q = turned(-swing) * (p - vec2(.82, -.30)); q.x += .82;
		float shaft = box(q - vec2(.44, 0.), vec2(.46, .038), .02), head = max(box(q, vec2(.165, .30), .03), abs(q.x) + abs(q.y) * .55 - .30), face = box(vec2(q.x, abs(q.y) - .285), vec2(.185, .035), .015);
		over(c, cover, vec3(.03, .015, .012), solid(min(min(shaft, head), face) - .022));
		over(c, cover, mix(vec3(.22, .09, .04), vec3(.52, .25, .10), smoothstep(-.04, .03, q.y)) * (.8 + .3 * step(.5, fract(q.x * 11. + q.y * 5.))), solid(shaft));
		vec3 iron = mix(vec3(.10, .09, .11), vec3(.42, .39, .42), smoothstep(-.18, -.05, q.x) * smoothstep(.1, -.05, q.x));
		over(c, cover, iron, solid(head)); over(c, cover, iron * 1.35, solid(face));
		float rune = min(abs(abs(q.x) + abs(q.y) * .7 - .10) - .014, max(abs(q.x) - .011, abs(q.y) - .10)); over(c, cover, ink.rgb * 2. + .15, solid(rune));
		c += ink.rgb * smoothstep(-.16, -.32, q.y) * k * .9; cover *= go * smoothstep(0., .1, u); painted = true;
	}
	else if (kind < 33.5) { // two tankards that meet at .42 of their life
		float k = clamp(u / .42, 0., 1.), gap = mix(.98, .285, k * k) + .10 * sin(3.14159 * clamp((u - .42) / .4, 0., 1.)), lean = mix(-.55, .16, k * k), go = 1. - smoothstep(.60, .85, u);
		vec2 q = vec2(abs(p.x) - gap, p.y + .12 - .08 * sin(3.14159 * k)); q = turned(-lean) * q;
		tankard(q * 1.12, 1., c, cover); cover *= go * smoothstep(0., .1, u); painted = true;
	}
	else if (kind < 34.5) { // powder: a ball of fire that turns into smoke
		float R = .30 + .55 * quick(u * 2.2), n = clouds(p * 3.1 / R * .8 + own * 40. + vec2(0., -t * .7)), n2 = clouds(p * 7. + own * 11. - t), d = r / R - .55 - .65 * n, heat = clamp(1.25 - u * 3.4 - r * .8 + (n2 - .5) * 1.2, 0., 1.);
		vec3 smoke = mix(vec3(.05, .045, .05), vec3(.30, .27, .26), n2 * smoothstep(-.6, .7, p.y / R)); c = mix(smoke, mix(ink.rgb * 1.3, vec3(1., .93, .62), smoothstep(.45, .95, heat)), smoothstep(.05, .45, heat));
		cover = smoothstep(.12, -.22, d) * (1. - smoothstep(.35, 1., u)) * mix(.75, 1., heat); painted = true;
	}
	else if (kind < 35.5) { // a comet's burst: a bright heart, long rays, a flat ring that runs out
		float e = pow(1. - u, 2.2), R = .95 * quick(u * 1.3), flat_ = length(p * vec2(1., 2.6));
		vec2 q = abs(turned(.2) * p), z = abs(turned(.985) * p);
		a = exp(-r * 8.) * 1.7 * e + (exp(-q.y * 55. - q.x * 2.2) + exp(-q.x * 55. - q.y * 2.6)) * e + (exp(-z.x * 70. - z.y * 5.) + exp(-z.y * 70. - z.x * 5.)) * .6 * e;
		float ring = exp(-pow((flat_ - R) / mix(.10, .02, u), 2.)); a += ring * (1. - u) * .9; c = mix(c, c.gbr, .35 * ring);
		a *= smoothstep(1., .75, r); hot = exp(-r * 8.) + .3 * ring;
	}
	else { // spellwork: lightning that jumps out from the middle
		float seed = floor(t * 17.) + own * 50., best = 0.;
		for (float i = 0.; i < 7.; i++) {
			float turn = 6.28318 * (i + .6 * hash(vec2(i, seed * .13))) / 7.; vec2 q = turned(-turn) * p; float far = (.55 + .42 * hash(vec2(i, 5. + seed))) * quick(u * 6.);
			q.y += (mist(vec2(q.x * 7., i * 9. + seed)) - .5) * .30 * smoothstep(0., .2, q.x) + (mist(vec2(q.x * 22., i * 5. + seed)) - .5) * .09;
			float on_ = step(0., q.x) * smoothstep(far, far - .12, q.x), d = abs(q.y); best = max(best, (exp(-d * 95.) * 1.3 + exp(-d * 17.) * .30) * on_ * (1. - .5 * q.x));
		}
		a = (best + exp(-r * 10.) * 1.3 * (1. - u)) * (1. - smoothstep(.35, 1., u)) * (.75 + .25 * hash(vec2(seed, 1.))); hot = smoothstep(.5, 1.2, best) + exp(-r * 14.);
	}
	if (kind < 90.) {
		float on = kind < 19.5 ? smoothstep(9.1, 8.7, abs(lies.x)) * smoothstep(6.3, 5.9, abs(lies.y)) : 1.;
		if (painted) { cover = clamp(cover * ink.a * on, 0., 1.); ALBEDO = c * cover; ALPHA = cover; }
		else { a = max(0., a) * ink.a * on; ALBEDO = mix(c, vec3(1.), clamp(hot, 0., 1.) * .85) * a; ALPHA = clamp(a * cover, 0., 1.); }
	}
}
