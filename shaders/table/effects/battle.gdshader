// What an arena adds to a fight: moonlight, lava, soot, a target, ale, a comet's burst. What stands up is solid.gdshader and swell.gdshader. One square each, told apart by its kind.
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

void fragment() {
	vec2 p = at;
	float kind = more.x, u = more.y, own = more.z, t = more.w, r = length(p), w = atan(p.y, p.x), a = 0., hot = 0., cover = 0.;
	vec3 c = ink.rgb; bool painted = false; // painted: c and cover are done, nothing shines through
	if (kind < .5) { // a moon's crescent that cuts; it leaves room round itself for its glow
		p *= 1.3; r *= 1.3;
		float head = mix(-2.1, 2.3, quick(u * 2.8)), body = max(r - .92, .86 - length(p + vec2(.20, 0.)));
		float seen = smoothstep(0., mix(.25, 1.3, smoothstep(.08, .35, u)), head - w) * mix(1., smoothstep(head - 3.6 * (1. - u), head, w), smoothstep(.2, .6, u)) * (1. - smoothstep(.55, 1., u)) * smoothstep(3.0, 2.2, abs(w)); // thin and gone where the angle begins again
		a = (solid(body) + exp(-max(body, 0.) * 13.) * .4 * smoothstep(1.26, 1., r)) * seen; hot = smoothstep(-.02, -.10, body) * .9 + smoothstep(.3, 0., abs(head - w)) * .5;
		a += line(r - .955, .004) * seen * .6;
	}
	else if (kind < 1.5) { // molten rock that breaks open and cools
		float R = (.45 + .5 * quick(u * 4.)) * (.8 + .3 * mist(vec2(w * 2.2 + own * 40., own * 9.)));
		vec2 z = p * 3.4 + own * 31.; z += (vec2(mist(z * 2.3), mist(z * 2.3 + 9.)) - .5) * 1.1; vec2 v = plates(z);
		float inside = smoothstep(R, R - .12, r), cool = smoothstep(.1, .85, u), wide = mix(.24, .05, cool) * (1.25 - r / R) * (.4 + 1.2 * mist(p * 6. + own * 5.));
		float glow = smoothstep(wide + .06, wide * .3, v.x), go = 1. - smoothstep(.62, 1., u + .15 * v.y);
		vec3 rock = vec3(.050, .030, .032) * (.6 + .9 * v.y) * (.55 + 1.1 * clouds(z * 4.1)) * mix(.6, 1.25, smoothstep(.0, .5, v.x)) + c * .09 * (1. - cool);
		c = mix(rock, mix(c, vec3(1., .62, .16), smoothstep(.6, 1., glow) * (1. - cool) * smoothstep(.9, .0, r)) * mix(1.5, .55, cool), glow);
		cover = inside * go * mix(.78, .92, glow); painted = true;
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
		float in_ = solid(r - R), foam = in_ * smoothstep(.76, 1., s + .20 * (mist(p * 5. + own * 5.) - .5)), pearls = smoothstep(.60, .78, mist(p * 5.5 + vec2(0., t * .3))) * .22;
		c = mix(ink.rgb * (.55 + .5 * smoothstep(-.6, .6, p.y - p.x * .4)), vec3(1., .93, .78), clamp(foam + pearls * in_, 0., 1.)); cover = in_ * go * mix(.52, .85, foam); painted = true;
		vec2 e = vec2(.03, 0.), z = p * 1.5 + own * 9. + t * .25; vec2 hill = vec2(clouds(z + e) - clouds(z - e), clouds(z + e.yx) - clouds(z - e.yx)) * 5. + p * smoothstep(.7, 1., s) * .9; c *= 1. + dot(hill, vec2(-.5, .8)) * .8; c += smoothstep(.80, 1.1, dot(normalize(vec3(-hill, 1.)), normalize(vec3(.42, -.62, .8)))) * .5 * (1. - foam);
	}
	else if (kind < 6.5) { // a whirl: arms of petals, leaves or water that turn inward
		float open = stay(u, .18, .5), turn = w * 1. + log(max(r, .02)) * 2.6 + t * 7., arms = .5 + .5 * sin(turn * 3.), n = mist(vec2(turn * 1.9, r * 7. - t * 2.));
		float bits = smoothstep(.52, .8, mist(vec2(turn * 5.3, r * 13. + own * 9.)));
		a = (pow(arms, 2.) * (.25 + .6 * n) + bits * pow(arms, .7) * .75) * smoothstep(.98, .6, r) * smoothstep(.04, .3, r) * open; hot = bits * .35 + .3 * pow(arms, 9.); cover = .3;
	}
	else if (kind < 8.5) { // the shadow of something that falls: it gathers until the thing lands at .42, then goes
		float k = clamp(u / .42, 0., 1.); a = 0.; c = vec3(0.); cover = smoothstep(1., .15, r / mix(1., .62, k)) * .55 * k * (1. - smoothstep(.55, .9, u)); painted = true;
	}
	else if (kind < 35.5) { // a comet's burst: a bright heart, long rays, a flat ring that runs out
		float e = pow(1. - u, 2.2), R = .95 * quick(u * 1.3), flat_ = length(p * vec2(1., 2.6));
		vec2 q = abs(turned(.2) * p), z = abs(turned(.985) * p);
		a = exp(-r * 8.) * 1.7 * e + (exp(-q.y * 55. - q.x * 2.2) + exp(-q.x * 55. - q.y * 2.6)) * e + (exp(-z.x * 70. - z.y * 5.) + exp(-z.y * 70. - z.x * 5.)) * .6 * e;
		float ring = exp(-pow((flat_ - R) / mix(.10, .02, u), 2.)); a += ring * (1. - u) * .9; c = mix(c, c.gbr, .35 * ring);
		a *= smoothstep(1., .75, r); hot = exp(-r * 8.) + .3 * ring;
	}
	else { // light that hangs about a thing: a soft ball
		a = pow(max(0., 1. - r), 2.) * stay(u, .2, .5); hot = smoothstep(.5, 0., r) * .3;
	}
	if (kind < 90.) {
		float on = kind > .5 && kind < 19.5 ? smoothstep(9.1, 8.3, abs(lies.x)) * smoothstep(5.7, 4.7, abs(lies.y)) : 1.;
		on *= smoothstep(1., .92, max(abs(at.x), abs(at.y))); // nothing reaches the rim of its square
		if (painted) { cover = clamp(cover * ink.a * on, 0., 1.); ALBEDO = c * cover; ALPHA = cover; }
		else { a = max(0., a) * ink.a * on; ALBEDO = mix(c, vec3(1.), clamp(hot, 0., 1.) * .85) * a; ALPHA = clamp(a * cover, 0., 1.); }
	}
}
