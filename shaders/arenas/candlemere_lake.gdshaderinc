// The lake under the castle: dark water with long swells, a road of moonlight, the snow mountains upside down, and the wakes and lanterns of the boats.
// MIRROR: it also shows what stands on its shore, from the picture itself. BOATS: a fleet is out (Candlemere.cs moves it).
#include "res://shaders/place.gdshaderinc"
#include "res://shaders/noise.gdshaderinc"
#include "res://shaders/heaven.gdshaderinc"
#include "res://shaders/shore.gdshaderinc"
uniform vec3 deep : source_color = vec3(.078, .188, .353);
uniform vec3 shoal : source_color = vec3(.165, .353, .502);
uniform vec3 bank : source_color = vec3(.141, .251, .424);
uniform vec3 snow : source_color = vec3(.55, .66, .84);
uniform vec3 foam : source_color = vec3(.784, .863, .957);
uniform vec3 polar : source_color = vec3(.25, .85, .62);
uniform float lights = 0.; // how strong the northern lights are
uniform float rise = .13;
#ifdef BOATS
uniform vec4 boats[6]; // place, the way it goes, how much of it is there
#endif
#ifdef MIRROR
uniform sampler2D seen : hint_screen_texture, repeat_disable, filter_linear;
uniform sampler2D distances : hint_depth_texture, repeat_disable, filter_nearest;
#endif
varying vec3 at;
varying vec3 eye;

void vertex() {
	at = VERTEX;
	eye = (inverse(MODEL_MATRIX) * vec4(CAMERA_POSITION_WORLD, 1.)).xyz;
}

float swell(vec2 q) {
	return g_noise(q * vec2(.045, .075) + vec2(arena_time * .10, -arena_time * .16)) * 1.6 + .5 * g_noise(q * .19 - vec2(arena_time * .21, arena_time * .15)) + .16 * g_noise(q * .7 + vec2(arena_time * .4, arena_time * .3));
}

void fragment() {
	vec2 q = at.xy;
	vec3 d = normalize(at - eye);
	float away = length(at - eye), far = smoothstep(150., 1100., away), land = off_shore(q), h0 = swell(q);
	vec2 tilt = vec2(swell(q + vec2(.8, 0.)) - h0, swell(q + vec2(0., .8)) - h0) * .16 * mix(1., .35, far);
	float white = 0.;
	vec3 fire = vec3(0.);
#ifdef BOATS
	vec3 side = normalize(vec3(-d.y, d.x, 0.)), up = cross(side, d);
	for (int i = 0; i < 6; i++) {
		if (boats[i].w <= 0.) continue;
		vec2 v = q - boats[i].xy, ahead = vec2(cos(boats[i].z), sin(boats[i].z));
		float back = 5. - dot(v, ahead), x = dot(v, vec2(-ahead.y, ahead.x));
		if (back > 0. && back < 90.) {
			float arm = abs(abs(x) - back * .30 - 1.), fade = exp(-back * .035) * boats[i].w;
			tilt += vec2(-ahead.y, ahead.x) * sign(x) * exp(-arm * .5) * fade * .10;
			white = max(white, smoothstep(1.2, .5, arm + 1.4 * g_noise(q * .5) * smoothstep(5., 60., back)) * fade * .8);
			white = max(white, smoothstep(2.2, .8, abs(x) + g_noise(q * .7 - ahead * arena_time) * 2.) * fade * .35);
		}
		// Its lantern stands on its head in the water and is drawn out by the swell.
		vec3 l = vec3(boats[i].xy + ahead * 5., 2. * at.z - at.z - 9.) - eye, m = l - d * dot(l, d);
		float mx = dot(m, side) + tilt.x * 34., my = dot(m, up), k = exp(-mx * mx / 2.6) * exp(-my * my / 150.) * boats[i].w;
		fire += vec3(1., .55, .20) * (smoothstep(.42, .5, k) * .55 + k * .30 + .10 * exp(-dot(v, v) / 420.) * boats[i].w);
	}
#endif
	vec3 n = normalize(vec3(-tilt, 1.)), r = reflect(d, n);
	r.z = abs(r.z) + .004;
	r = normalize(r);
	float mirrored = .06 + .94 * pow(1. - max(0., -dot(d, n)), 3.2), depth = clamp(land / 24., 0., 1.);
	vec3 under = mix(shoal * (.8 + .4 * g_noise(q * .3)), deep, sqrt(depth));

	// Sky, the northern lights, and a far bank of mountains with snow on their light side.
	vec3 sky = heaven(r);
	float az = atan(r.y, r.x), hill = rise * (.45 + .9 * g_noise(vec2(az * 5. + 9., 2.)) + .30 * abs(g_noise(vec2(az * 17., 5.)) * 2. - 1.));
	sky += polar * lights * smoothstep(.04, .16, r.z) * smoothstep(.75, .2, r.z) * (.35 + .9 * g_noise(vec2(az * 9. + arena_time * .05, arena_time * .09)));
	float face = g_noise(vec2(az * 23., r.z * 40.));
	sky = mix(mix(bank, snow * .62, smoothstep(.45, .5, face) * smoothstep(.02, .09, r.z)), sky, smoothstep(hill - .004, hill + .004, r.z));
	sky += vec3(1., .96, .84) * smoothstep(.9966, .9976, dot(r, sun)) * .9;
#ifdef MIRROR
	{
		vec3 p = VERTEX, way = normalize((VIEW_MATRIX * MODEL_MATRIX * vec4(r, 0.)).xyz);
		float unit = length(MODEL_MATRIX[0].xyz), last = 0., t = 7. * unit;
		for (int i = 0; i < 18; i++) {
			vec3 s = p + way * t;
			vec4 c = PROJECTION_MATRIX * vec4(s, 1.);
			vec2 uv = c.xy / c.w * .5 + .5;
			if (c.w <= 0. || uv.x < 0. || uv.x > 1. || uv.y < 0. || uv.y > 1.) break;
			vec4 b = INV_PROJECTION_MATRIX * vec4(uv * 2. - 1., textureLod(distances, uv, 0.).r, 1.);
			float behind = b.z / b.w - s.z;
			if (behind > 0. && behind < (t - last) * 1.6 + 2. * unit) {
				// Close in on the edge that was stepped over, so that it isn't cut in stairs.
				float a = last, z = t;
				for (int j = 0; j < 4; j++) {
					float mid = (a + z) * .5;
					vec3 m = p + way * mid;
					c = PROJECTION_MATRIX * vec4(m, 1.);
					vec2 w = c.xy / c.w * .5 + .5;
					b = INV_PROJECTION_MATRIX * vec4(w * 2. - 1., textureLod(distances, w, 0.).r, 1.);
					if (b.z / b.w > m.z) { z = mid; uv = w; } else a = mid;
				}
				vec2 e = smoothstep(vec2(0.), vec2(.12), uv) * smoothstep(vec2(0.), vec2(.12), 1. - uv);
				sky = mix(sky, textureLod(seen, uv, 0.).rgb, e.x * e.y);
				break;
			}
			last = t;
			t *= 1.36;
		}
	}
#endif
	vec3 c = mix(under, sky, clamp(mirrored, 0., 1.) * .88);
	// Flakes of light on the crests, and the road that leads to the moon.
	{
		vec2 m = normalize(sun.xy), v = q - eye.xy;
		float ahead = dot(v, m), side_ = abs(v.x * m.y - v.y * m.x) / max(20., ahead), grain = mix(1., .22, far);
		float flake = g_noise(vec2(dot(q, vec2(m.y, -m.x)) * .22, dot(q, m) * .75 - arena_time * .55) * grain), beam = exp(-side_ * side_ * 34.) * step(0., ahead);
		c += vec3(.62, .74, .90) * (smoothstep(.60 - .14 * far, .66 + .20 * far, flake) * beam * mix(.62, .42, far) + beam * .08);
		c += snow * smoothstep(.80, .86, flake * .7 + .3 * g_noise(q * .05 + arena_time * .05)) * .16;
	}
	c += fire;
	// Where it meets the land a line of foam comes and goes.
	float line = smoothstep(.9, .5, abs(land - 1.8 - 1.2 * sin(arena_time * .5 + q.x * .04) - 1.6 * g_noise(q * .10))) * step(.36, g_noise(q * .05 + 3.));
	white = max(white, line * .6);
	c = mix(c, foam, clamp(white, 0., 1.) * .75 * (1. - .6 * far));
	ALBEDO = haze(c, -VERTEX.z * .8);
}
