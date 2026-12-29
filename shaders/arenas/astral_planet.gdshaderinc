// The ringed blue planet close below: a ball met by the line of sight. Its picture holds plain heights (r), rain (g), ridges (b) and clouds (a);
// (QUALITY 0 to 3 says how much of it) coasts, woods, snow and the edges of the clouds are cut from them here, so they stay sharp from every seat.
#include "res://shaders/arenas/astral_far.gdshaderinc"
uniform sampler2D map : filter_linear_mipmap, repeat_enable;
uniform vec3 centre;
uniform float dist = 1.8;
uniform mat3 globe; // from the sky's axes to the planet's own
uniform vec3 ring = vec3(1.32, 1.75, 2.12);
varying vec3 way;

void vertex() {
	way = VERTEX;
	POSITION = far_off(VERTEX, VIEW_MATRIX, PROJECTION_MATRIX);
}

float cut(float edge, float x, float w) { return smoothstep(edge - w, edge + w, x); }

vec3 ground(vec4 m, float cold, float w) {
	float h = m.r;
	vec3 c = vec3(.012, .070, .235);
	c = mix(c, vec3(.018, .155, .375), cut(.30, h, w));
	c = mix(c, vec3(.045, .330, .500), cut(.415, h, w));
	c = mix(c, vec3(.200, .620, .620), cut(.470, h, w));
	c = mix(c, vec3(.780, .690, .480), cut(.500, h, w));
	vec3 land = mix(vec3(.640, .470, .260), vec3(.330, .460, .150), cut(.42, m.g, w));
	land = mix(land, vec3(.110, .310, .130), cut(.56, m.g - .25 * (h - .5), w));
	land = mix(land, vec3(.390, .300, .250), cut(.66, m.b * smoothstep(.5, .62, h) + .35 * (h - .5), w));
	land = mix(land, vec3(.900, .930, .960), cut(.88, m.b * smoothstep(.55, .7, h) + .6 * (h - .5) + .35 * cold * cold, w));
	c = mix(c, land, cut(.516, h, w));
	c = mix(c, vec3(.640, .800, .900), cut(.915, cold, w * .7));
	return mix(c, vec3(.900, .950, .980), cut(.940, cold, w * .7));
}

void fragment() {
	vec3 d = normalize(way), c = vec3(0.);
	float b = dot(d, centre) * dist, miss = sqrt(max(0., dist * dist - b * b)), px = max(fwidth(miss), 1e-5), body = 1. - smoothstep(1. - px, 1. + px, miss);
	vec3 out_ = d * b - centre * dist;
	// The air around it, seen against the dark.
	float height = max(0., miss - 1.), lit = smoothstep(-.32, .5, dot(out_ / max(miss, .001), sun));
	vec3 air = (vec3(.20, .52, 1.) * exp(-height * 36.) * 1.15 + vec3(.62, .85, 1.) * exp(-height * 130.) * .7) * lit + vec3(.08, .22, .58) * exp(-height * 9.) * .30 * lit;
	if (body > 0.) {
		vec3 n = normalize(d * (b - sqrt(max(0., 1. - miss * miss))) - centre * dist), p = globe * n;
		float facing = max(0., dot(n, -d)), day = dot(n, sun), light = daylight(day), lod = max(0., log2(px / max(.2, facing) * 326.) - .3);
		vec2 at = on_ball(p) + vec2(arena_time * .00022, 0.), over = on_ball(p) + vec2(arena_time * .00042, 0.);
		vec4 m = textureLod(map, at, lod);
		float w = clamp(px / max(.25, facing) * 3.5, .003, .05);
#if QUALITY > 1
		// Small bays and islands that the picture is too coarse for.
		float fine = g_noise(at * vec2(520., 260.)) * .6 + g_noise(at * vec2(1240., 620.)) * .4 - .5;
		m.rgb += fine * vec3(.030, .10, .13);
#endif
		float cold = abs(p.z) + (m.b - .4) * .09;
		c = ground(m, cold, w);
		// Which way the sun lies on the map.
		vec3 east = normalize(cross(vec3(0., 0., 1.), p) + vec3(1e-5, 0., 0.)), north = cross(p, east), s = globe * sun;
		vec2 toward = vec2(dot(s, east) / TAU / max(.3, sqrt(1. - p.z * p.z)), -dot(s, north) / PI);
		float shore = cut(.516, m.r, w), cloud = textureLod(map, over, lod).a;
#if QUALITY > 0
		float rise = textureLod(map, at + toward * .006, lod).r - m.r + (textureLod(map, at + toward * .004, lod).b - m.b) * .22;
		c *= mix(1., clamp(1. - rise * 5., .62, 1.28), shore);
#endif
#if QUALITY > 1
		cloud += (fine * .5 + g_noise(over * vec2(300., 150.)) - .5) * .13;
#endif
		// No sheet of cloud lies unbroken: openings drift through the thick ones.
		cloud -= .42 * smoothstep(.62, .78, cloud) * smoothstep(.36, .62, g_noise(over * vec2(58., 29.) + 2. * g_noise(over * vec2(21., 11.)) + arena_time * .004));
		float cw = max(w * 1.6, .012), high = .55 * cut(.60, cloud, cw * 2.) + .45 * cut(.70, cloud, cw);
#if QUALITY > 0
		// Clouds throw a shadow on the sea below them, and one side of them is in the light.
		c *= 1. - .5 * cut(.63, textureLod(map, over + toward * .010, lod).a, .03) * (1. - high);
		float thick = textureLod(map, over + toward * .007, lod).a - cloud;
		c = mix(c, mix(vec3(.86, .91, .98), vec3(.50, .63, .84), smoothstep(-.03, .08, thick)), high * .95);
#else
		c = mix(c, vec3(.90, .94, 1.), high * .95);
#endif
		// The sun on open water.
		float glint = max(0., dot(n, normalize(sun - d)));
		glint *= glint; glint *= glint;
		float g2 = glint * glint * glint;
		c += vec3(1., .80, .55) * (pow(glint, 60.) * 1.3 + g2 * .14) * (1. - shore) * (1. - high) * light;
		// The ring's shadow falls over the day side.
		vec3 pole = transpose(globe) * vec3(0., 0., 1.);
		float along = -dot(n, pole) / dot(sun, pole);
		if (along > 0.) {
			float r = length(n + sun * along);
			c *= 1. - .55 * smoothstep(ring.x, ring.x + .08, r) * (1. - smoothstep(ring.z - .12, ring.z, r)) * (1. - .8 * (1. - smoothstep(.01, .03, abs(r - ring.y))));
		}
		c *= light * .86 + .007;
		c += vec3(.80, .27, .06) * smoothstep(-.13, .05, day) * (1. - smoothstep(.04, .28, day)) * (.16 + high) * .45;
		float night = 1. - smoothstep(-.16, .02, day);
		if (night > 0.) {
			// Towns by the coast and along the valleys.
			float dwell = shore * (1. - smoothstep(.62, .74, m.r)) * (1. - cut(.80, cold, .02)) * smoothstep(.36, .5, m.g) * (1. - .85 * high), crowd = g_noise(at * vec2(110., 55.));
			float town = smoothstep(.60, .80, crowd) * smoothstep(.45, .8, g_noise(at * vec2(1500., 750.))) + .55 * smoothstep(.70, .80, g_noise(at * vec2(400., 200.)));
			c += vec3(1., .62, .24) * town * dwell * night * 1.25;
#if QUALITY > 1
			// Curtains of polar light, and storms that flash far below.
			float crown = p.z * sign(p.z), lon = atan(p.y, p.x), sway = .025 * sin(lon * 3. + arena_time * .11) + .02 * sin(lon * 7. - arena_time * .17), veil = crown - .845 - sway;
			float fold = .35 + .65 * g_noise(vec2(lon * 26. + 3. * g_noise(vec2(lon * 6., arena_time * .12)), arena_time * .35));
			c += (vec3(.10, .95, .52) * exp(-abs(veil) * 70.) + vec3(.45, .22, .85) * exp(-abs(veil - .022) * 60.) * .55) * fold * night * .85;
			vec2 cell = floor(over * vec2(34., 17.)), beat = vec2(g_hash(cell + floor(arena_time * .7)), fract(arena_time * .7));
			float flash = step(.955, beat.x) * exp(-beat.y * 7.) * (.6 + .4 * sin(beat.y * 60.));
			c += vec3(.62, .74, 1.) * flash * high * night * .8 * smoothstep(.75, .1, length(fract(over * vec2(34., 17.)) - .5) * 1.6);
#endif
		}
		c = mix(c, vec3(.34, .66, .95) * (light + .03), .8 * pow(1. - facing, 2.3));
	}
	// Air adds light to what is behind it, the body covers it.
	c = seen(c * body + air * (1. - body));
	ALPHA = max(body, max(c.r, max(c.g, c.b)));
	ALBEDO = c / max(ALPHA, .001);
}
