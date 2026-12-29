// A card that breaks. way: 0 splinters that fly, 1 it burns from where it was struck, 2 petals or leaves on the wind, 3 it runs out like water, 4 drawn together to a star, 5 pages that rise.
shader_type spatial;
render_mode unshaded, blend_mix, depth_draw_never, cull_disabled, shadows_disabled, fog_disabled;
#include "common.gdshaderinc"
uniform sampler2D front : source_color, filter_linear_mipmap, hint_default_black;
uniform sampler2D back : source_color, filter_linear_mipmap, hint_default_black;
uniform float up = 1.; // 1: its picture lay up
uniform float birth = 0.;
uniform float life = 1.;
uniform float chance = 0.;
uniform float way = 0.;
uniform vec2 struck = vec2(0.); // in parts of the card
uniform vec3 push = vec3(0.);
uniform vec3 ink = vec3(1., .5, .2);
uniform vec3 second = vec3(1., .8, .5);
varying flat float u;
varying flat float mine;
varying vec2 place;

vec3 round_(vec3 q, vec3 axis, float turn) { float c = cos(turn), s = sin(turn); return q * c + cross(axis, q) * s + axis * dot(axis, q) * (1. - c); }

void vertex() {
	// COLOR.rg: the middle of the splinter, b: chance. UV2.x: 1 at its rim, 0 in its middle.
	float t = max(0., now - birth);
	u = clamp(t / life, 0., 1.);
	vec2 m = COLOR.rg * 2. - 1.;
	place = VERTEX.xy;
	float k = fract(COLOR.b * 7.31 + chance), k2 = fract(COLOR.b * 17.7 + chance * 3.), e = (1. - exp(-t * 3.2)) / 3.2;
	mine = k;
	vec2 away = m - struck; float d = length(away) + .05;
	vec3 axis = normalize(vec3(k - .5, k2 - .5, k * k2 - .2) + .001), q = VERTEX - vec3(m, 0.);
	if (way < .5) {
		vec3 v = vec3(away / d * (1.1 + 1.7 * k) / (.5 + d), 1.2 + 2.4 * k2) + push;
		q = round_(q * (1. - .55 * u), axis, t * (3. + 9. * k));
		VERTEX = vec3(m, 0.) + q + v * e; VERTEX.z = max(.01, VERTEX.z - 2.6 * t * t * .5);
	}
	else if (way < 1.5) {
		// Ash curls up a little where the fire has passed.
		float burnt = smoothstep(d * .55, d * .55 + .45, u * 1.3);
		q = round_(q * (1. - .45 * burnt), axis, burnt * (k - .5) * 4.);
		VERTEX = vec3(m, 0.) + q + vec3((k - .5) * .5, (k2 - .5) * .5, .4 + 1.1 * k2) * burnt * burnt + vec3(0., 0., .01);
	}
	else if (way < 2.5) {
		// Let go one after the other, from the place of the blow, and carried off in a turning wind.
		float go = max(0., t - d * .28 - k * .08), g = 1. - exp(-go * 2.2), a = go * (2.2 + 1.6 * k) + k2 * 6.28;
		q = round_(q * (1. - .35 * g), axis, go * (4. + 5. * k));
		VERTEX = vec3(m, 0.) + q + push * .35 * g + vec3(away * .9 * g + vec2(cos(a) - cos(k2 * 6.28), sin(a) - sin(k2 * 6.28)) * .34 * g, g * (.5 + .9 * k2) + .02);
	}
	else if (way < 3.5) {
		// Softens into waves and runs outward, flat.
		float g = u * u; vec2 o = VERTEX.xy; float r = length(o - struck);
		o += (o - struck) * g * (1.3 + .6 * sin(atan(o.y, o.x) * 5. + chance * 20.)) + vec2(sin(o.y * 14. + t * 9.), cos(o.x * 14. - t * 8.)) * .05 * smoothstep(0., .3, u);
		VERTEX = vec3(o, .02 + .10 * sin(r * 14. - t * 15.) * smoothstep(0., .15, u) * (1. - u));
	}
	else if (way < 4.5) {
		// A moment's stand, then all of it falls into one point.
		float g = smoothstep(.12, .82, u + .12 * k), a = g * g * 5.5; vec2 o = (m + away / d * .28 * sin(3.14159 * smoothstep(0., .45, u))) * (1. - g * g);
		o = turned(a) * o; q = round_(q * (1. - .85 * g), axis, t * (2. + 6. * k));
		VERTEX = vec3(o, 0.) + q + vec3(0., 0., .05 + .55 * sin(3.14159 * g) + .25 * k2 * g);
	}
	else {
		// Sheets that lift and climb in a spiral.
		float go = max(0., t - k * .22), g = 1. - exp(-go * 2.), a = go * (3.4 + k); vec2 o = turned(a) * (m * (1. + .9 * g));
		q = round_(q * (1. - .3 * g), axis, go * (2.5 + 3. * k2));
		VERTEX = vec3(o + push.xy * .2 * g, .02 + go * (1.1 + 1.3 * k2)) + q;
	}
}
void fragment() {
	vec3 lies = normalize(cross(dFdx(VERTEX), dFdy(VERTEX))); float lum = mix(1., .62 + .62 * abs(dot(lies, normalize(vec3(-.35, .55, .76)))), smoothstep(.02, .15, u));
	vec3 c = mix(texture(back, UV).rgb, texture(front, UV).rgb, up);
	float flash = .5 * smoothstep(0., .08, .08 - u);
	if (way < .5) {
		float rim = smoothstep(.72 - .35 * u, 1., UV2.x), burn = smoothstep(.15, .9, u);
		c = mix(c, ink * (1.6 - burn), clamp(rim * (1. - burn * .4) + flash, 0., 1.));
		ALBEDO = mix(c, ink * .35, burn * .6);
		ALPHA = 1. - smoothstep(.55, 1., u + .25 * rim * u);
	}
	else if (way < 1.5) {
		float n = clouds(place * 7. + chance * 30.), front_ = u * 1.55 - length(place - struck) * .62 - (n - .5) * .5, edge = smoothstep(-.02, .04, front_) * smoothstep(.20, .06, front_);
		c = mix(c, vec3(.03, .02, .02), smoothstep(-.14, .0, front_));
		ALBEDO = c + mix(ink, second, smoothstep(.10, .03, front_)) * edge * 2.2 + ink * flash;
		ALPHA = (1. - smoothstep(.13, .22, front_)) * (1. - smoothstep(.85, 1., u));
	}
	else if (way < 2.5) {
		float leaf = smoothstep(.10, .42, u + .1 * mine), rim = smoothstep(.6, 1., UV2.x);
		c = mix(c, mix(ink, second, mine) * (.75 + .35 * UV2.x), leaf * .92); ALBEDO = c + second * (flash + rim * .35 * (1. - leaf));
		ALPHA = 1. - smoothstep(.62, 1., u + .15 * mine);
	}
	else if (way < 3.5) {
		float n = mist(place * 9. + vec2(0., u * 5.) + chance * 9.), foam = smoothstep(.55, .75, n) * smoothstep(.1, .4, u);
		c = mix(c, ink * (.6 + .6 * n), smoothstep(.05, .5, u) * .8); ALBEDO = c + second * (foam * .8 + flash);
		ALPHA = (1. - smoothstep(.4, 1., u)) * mix(1., .55 + .6 * n, smoothstep(.1, .4, u));
	}
	else if (way < 4.5) {
		float rim = smoothstep(.55, 1., UV2.x), g = smoothstep(.1, .8, u);
		c = mix(c, mix(ink, second, mine), g * .85); ALBEDO = c + ink * (rim * 1.3 * smoothstep(0., .2, u) + flash) + second * g * .7;
		ALPHA = 1. - smoothstep(.84, 1., u);
	}
	else {
		float g = smoothstep(.12, .5, u), lines = step(.5, fract(UV.y * 34.)) * .16, burn = smoothstep(.55, .95, u + .1 * mine);
		c = mix(c, vec3(.86, .76, .56) * (1. - lines), g * .85); c = mix(c, ink * 1.5, clamp(smoothstep(.75 - .6 * burn, 1., UV2.x) * burn + flash, 0., 1.));
		ALBEDO = c; ALPHA = 1. - smoothstep(.72, 1., u + .1 * mine);
	}
	if (way < .5 || way > 1.5 && way < 2.5 || way > 3.5) ALBEDO *= lum;
}
