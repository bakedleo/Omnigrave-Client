// The open sea on a bright, windy afternoon, out to its horizon: long swell with sharp crests, drawn foam, the ship's own wash and wake.
#include "res://shaders/arenas/corsair_ship.gdshaderinc"
#include "res://shaders/heaven.gdshaderinc"
// Which way, length, height; and the phase of each.
const vec4 SWELL[7] = { vec4(.301, .954, 610., 12.), vec4(-.423, .906, 372., 7.5), vec4(.741, .671, 214., 4.5), vec4(-.12, .993, 121., 2.6), vec4(.971, -.24, 71., 1.5), vec4(-.769, .639, 43., .92), vec4(.451, .892, 27., .5) };
const float PHASE[7] = { 0., 1.7, 4., .6, 2.6, 5.2, 1.1 };
#ifdef LOW
const int MANY = 5;
#else
const int MANY = 7;
#endif
uniform vec3 arms[5];
// 1 for a sheltered bay with the ship at anchor.
uniform float still = 0.;
// Middle and half size of each island, in the ship's measure.
uniform vec4 isles[4];
uniform int isle_count = 0;
varying vec3 at;
varying vec3 seen;
varying vec2 rest;

void vertex() {
	vec3 o = VERTEX;
	vec2 q = o.xy;
	seen = (inverse(MODEL_MATRIX) * vec4(CAMERA_POSITION_WORLD, 1.)).xyz;
	float r = length(q), hush = (1. - smoothstep(900., 2900., r)) * mix(mix(.5, 1., smoothstep(40., 170., abs(q.x) + max(0., abs(q.y + 38.) - 225.))), .3, still);
	for (int i = 0; i < MANY; i++) {
		vec4 w = SWELL[i];
		float k = TAU / w.z, a = k * dot(q, w.xy) - sqrt(k * 78.) * .62 * arena_time + PHASE[i], h = w.w * hush * (1. - smoothstep(.9, 2.4, k * r * .049));
		o.z += h * sin(a);
		o.xy += w.xy * h * .86 * cos(a);
	}
	rest = q;
	at = o;
	VERTEX = o;
}

void fragment() {
	// There is no sea inside the ship.
	if (at.y > -258. && at.y < 187. && abs(at.x) < ship_half(at.y) - 1.5) discard;
	vec3 eye = seen - at;
	float far = length(eye), t = arena_time;
	eye /= far;
	vec2 q = rest, slope = vec2(0.);
	float pinch = 0., lift = 0., px = far * .0011 / max(.05, eye.z), hush = mix(1., .45, still);
	for (int i = 0; i < MANY; i++) {
		vec4 w = SWELL[i];
		float k = TAU / w.z, a = k * dot(q, w.xy) - sqrt(k * 78.) * .62 * t + PHASE[i], h = w.w * mix(1., .3, smoothstep(.03, .1, k)) * (1. - smoothstep(.5, 2.2, k * px)) * hush, s = sin(a);
		slope += w.xy * (k * h * cos(a));
		pinch += k * h * .86 * s;
		lift += h * s;
	}
	slope /= max(.35, 1. - pinch * .8);
	lift /= hush;
	// Wind on the water: small ripples near, longer strokes further out, both in gusts.
	vec4 gust = t_noise(q * .011 - t * .05);
	float near = 1. - smoothstep(60., 420., far), mid = 1. - smoothstep(400., 1500., far);
	vec2 rip = t_cells(q * vec2(.12, .17) + vec2(.16, -.4) * t).zw * .05 * mid;
#ifndef LOW
	rip += t_cells(q * vec2(.45, .62) + vec2(.35, -1.1) * t).zw * .06 * near;
#endif
	vec3 n = normalize(vec3(-slope - rip * (.45 + .9 * gust.x), 1.));
	float f0 = .02 + .98 * pow(1. - max(0., dot(eye, n)), 5.);
	vec3 r = reflect(-eye, n);
	r.z = abs(r.z) + .02;
	r = normalize(r);
	// Deep blue in the troughs, turquoise where the crests are thin and the low sun shines through them. Drawn in broad steps.
	float crest0 = smoothstep(-7., 16., lift), crest = .45 * smoothstep(.27, .4, crest0) + .35 * smoothstep(.54, .64, crest0) + .2 * crest0, back = pow(max(0., dot(eye.xy, -normalize(SUN.xy))) * .5 + .5, 2.);
	vec3 body = mix(vec3(.03, .26, .38), vec3(.1, .56, .58), crest);
	body += vec3(.03, .56, .47) * .6 * pow(crest, 1.8) * (.35 + .75 * back) * (.3 + .7 * smoothstep(0., .4, length(slope))) * (1. - .5 * smoothstep(200., 900., far));
	// Shadows of clouds pass over it.
	float cloud = smoothstep(.5, .6, t_noise(q * .0016 + vec2(.011, .019) * t).z) * smoothstep(60., 240., length(q));
	body *= (.62 + .62 * max(0., dot(n, SUN))) * (1. - .22 * cloud);

	// Land under the water: sand shows through, and the net of light on it.
	float shore = 0., beach = -1.;
	for (int i = 0; i < isle_count; i++) {
		vec2 u = (at.xy - isles[i].xy) / isles[i].zw;
		float a = atan(u.y, u.x), X = isles[i].x * .36 - 197., Y = isles[i].y * .36 + 12.;
		beach = max(beach, 1. + .12 * sin(a * 3. + X) + .07 * sin(a * 5. + Y) - length(u));
	}
	if (beach > -.6) {
		float shallow = smoothstep(-.5, 0., beach);
		vec3 sand = vec3(.36, .62, .5) * (1. + .5 * t_net(at.xy * .035) * near);
		body = mix(body, sand, shallow * .8);
		float wave = beach * 7. + t * .35 + t_noise(at.xy * .03).x * 1.4, e = fwidth(wave);
		shore = smoothstep(.72 - e, .8, fract(wave)) * smoothstep(-.42, -.06, beach) + smoothstep(-.05, -.03, beach + .03 * sin(t * .8 + gust.y * 9.));
	}
	vec3 col = mix(body, heaven(r) * .9, clamp(f0, 0., 1.) * .55);
	float s = max(0., dot(r, SUN));
	col += vec3(1., .9, .7) * (pow(s, 420.) * 2.4 * (.5 + near) + pow(s, 60.) * .3 + pow(s, 14.) * .04) * (1. - .6 * cloud);

	// Foam is drawn: clean loops and long licks that follow the swell.
	vec2 p = q + (gust.yz - .5) * 26.;
	float web = 1. - smoothstep(.04, .2, t_cells(q * .2 + rip).x), hazy_ = smoothstep(2.5, 9., px);
	vec2 lp = p * vec2(.05, .075) + vec2(0., .02 * t);
	float loops = 1. - smoothstep(.03, .24, t_cells(lp).x);
	float licks = abs(t_noise(vec2(dot(p, vec2(.3, .95)) * .012 - t * .04, dot(p, vec2(-.95, .3)) * .055)).w - .5);
	float zone = smoothstep(.42, .62, crest0 + .45 * (gust.z - .5));
	float foam = max(smoothstep(.7, .78, loops) * zone, smoothstep(.028, .018, licks) * smoothstep(.45, .58, t_noise(q * .02 + 4.).x) * .85);
	// Along her side, in her wake and from her bow.
	float gap = abs(at.x) - ship_half(at.y) - 1., along = step(-268., at.y) * step(at.y, 191.), wash = exp(-max(0., gap) * .11) * along, churn = wash * .7;
	if (still < .5) {
		float behind = at.y - 188., wide = 19. + behind * .16, wake = step(0., behind) * exp(-behind * .0055) * (1. - smoothstep(wide * .55, wide, abs(at.x)));
		float arrow = abs(abs(at.x) - (8. + (at.y + 262.) * .31)), bow = exp(-arrow * .13) * step(-262., at.y) * exp(-(at.y + 262.) * .0052);
		churn = max(max(wash * 1.25, wake * 1.05), bow * .95);
	}
	foam = max(foam, smoothstep(.42, .5, churn * (.45 + .6 * loops + .25 * web)));
	// Rings about the kraken's arms.
	for (int i = 0; i < 5; i++) if (arms[i].z > .05) {
		float R = arms[i].z * 1.25 + 1.5, d = length(at.xy - arms[i].xy) + (t_noise(at.xy * .32 + t * .25).x - .5) * 5.;
		foam = max(foam, max(step(d, R + 1.6), step(abs(d - R - 4.2 - 1.4 * sin(t * 1.3)), .45) * step(.42, t_noise(at.xy * .21 - t * .1).y)));
	}
	foam = mix(foam, .3 * zone, hazy_);
	foam = max(foam, shore) * mix(1., .5, smoothstep(250., 900., far)) * (1. - smoothstep(1000., 2600., far));
	vec3 lit = mix(vec3(.5, .66, .74), vec3(1., .985, .94), clamp(.4 + .9 * dot(n, normalize(SUN + vec3(0., 0., .45))), 0., 1.)) * (1. - .18 * cloud);
	col = mix(col, vec3(.05, .5, .48), clamp(churn * .5, 0., .5) * (1. - foam));
	col = mix(col, lit, clamp(foam, 0., 1.) * .93);
	ALBEDO = mix(col, heaven(normalize(vec3(-eye.xy, .012))), smoothstep(700., 3000., far) * .94);
}
