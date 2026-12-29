// Everything solid in an arena. Two broad tones of light, a cool shade that is never black, thin sky light along upper edges.
// UNTURNED: leaves and grass are lit like the ground they grow from, on both sides.
// COLOR.rgb is the root of the colour (more steps in the dark), COLOR.a how rough it is. CUSTOM0: metal, sway, glow, -. CUSTOM1.x: which motion.
#include "res://shaders/place.gdshaderinc"
#include "res://shaders/moves.gdshaderinc"
#include "res://shaders/noise.gdshaderinc"

uniform vec3 sky_up = vec3(1.);
uniform vec3 sky_down = vec3(.3);
uniform int suns = 0;
uniform vec3 sun_way[3];
uniform vec3 sun_light[3];
uniform int lamps = 0;
uniform vec3 lamp_at[8];
uniform vec3 lamp_light[8];
uniform vec3 lamp_reach[8]; // how far, how fast it fades, how much it flickers
uniform vec3 cast_way = vec3(0., 0., 1.);
uniform vec3 cast_light = vec3(0.);
uniform float shine = 1.;
#ifdef MAP
uniform sampler2D map : source_color, filter_linear_mipmap_anisotropic;
#endif
#ifdef CUTOUT
uniform float cutout = .5;
#endif
#ifdef CLOTH
uniform sampler2D ink : source_color, filter_linear_mipmap_anisotropic;
#endif
#ifdef EMIT
uniform vec3 emit = vec3(0.);
#endif

varying vec3 at;
varying vec3 face;
varying vec4 kind;
varying vec3 shadowed;

void vertex() {
#ifdef MANY
	kind = INSTANCE_CUSTOM;
#else
	kind = CUSTOM0;
#endif
#ifdef MOVES
	mat4 m = move_of(CUSTOM1.x);
	VERTEX = (m * vec4(VERTEX, 1.)).xyz;
	NORMAL = normalize(mat3(m) * NORMAL);
#endif
	vec3 w = (MODEL_MATRIX * vec4(VERTEX, 1.)).xyz;
#ifdef SWAY
	{
		vec3 p = to_arena(w);
		float t = arena_time;
		vec2 blow = vec2(sin(t * 1.1 + p.x * .5 + p.y * .3) + .5 * sin(t * 2.3 + p.y * 1.1 + p.z), cos(t * .9 + p.y * .6) + .4 * sin(t * 2.9 + p.x * 1.3 + p.z * .7));
		p.xy += blow * kind.y * .4 * SWAY_FOOT;
		w = to_godot(p);
		VERTEX = (inverse(MODEL_MATRIX) * vec4(w, 1.)).xyz;
	}
#endif
	at = to_arena(w);
	face = to_arena(normalize(MODEL_NORMAL_MATRIX * NORMAL));
#ifdef SURFACE
	sight = to_arena(CAMERA_POSITION_WORLD) - at;
#endif
}

float falls(float c) {
#ifdef PLAIN
	return c;
#else
	return mix(c, .5 * smoothstep(.03, .13, c) + .22 * smoothstep(.38, .5, c) + .2 * c, .8);
#endif
}

vec3 gloss(vec3 n, vec3 v, vec3 l, float a, vec3 f0) {
	vec3 h = normalize(l + v);
	float nl = max(dot(n, l), 0.), nv = max(dot(n, v), 0.), nh = max(dot(n, h), 0.), a2 = a * a, d = nh * nh * (a2 - 1.) + 1.;
	float g = .5 / max(nl * sqrt(a2 + (1. - a2) * nv * nv) + nv * sqrt(a2 + (1. - a2) * nl * nl), 1e-5);
	return (f0 + (1. - f0) * pow(1. - max(dot(v, h), 0.), 5.)) * (g * a2 / (PI * d * d));
}

vec3 finish(vec3 o, vec3 base) {
#ifndef PLAIN
	float lum = dot(o, vec3(.3, .59, .11));
	o = max(mix(vec3(lum), o, 1.24), 0.);
	o += base * vec3(.08, .136, .24) * (1. - smoothstep(.02, .3, lum));
	vec3 over = max(o - .72, 0.);
	o = min(o, vec3(.72)) + over / (1. + over * 3.4);
#endif
	return o;
}

void fragment() {
	vec3 base = COLOR.rgb * COLOR.rgb;
	float rough = clamp(COLOR.a, .05, 1.), metal = kind.x, clear = 1.;
#ifdef MAP
#ifdef BENDS
	vec4 t = texture(map, UV + bend(at.xy));
#else
	vec4 t = texture(map, UV);
#endif
	base *= t.rgb;
	clear = t.a;
#ifdef CUTOUT
	if (t.a < cutout) discard;
#endif
#endif
#ifdef CLOTH
	{
		vec4 drawn = texture(ink, UV);
		base = mix(base, drawn.rgb, drawn.a);
	}
#endif
#ifdef SURFACE
	vec3 embers = vec3(0.);
	surface(at, normalize(face), UV, base, embers, rough);
#endif
#ifndef PLAIN
	base = pow(max(base, 0.), vec3(.74)) * .84;
#endif
	vec3 n = normalize(face), eye = to_arena(CAMERA_POSITION_WORLD), v = normalize(eye - at);
#ifndef UNTURNED
	if (!FRONT_FACING) n = -n;
#endif
	vec3 f0 = mix(vec3(.04), base, metal), flat_ = base * (1. - metal) / PI;
	float a = rough * rough, wet = shine;
#ifdef CLOTH
	{
		// No lamp mirrors itself on the ground the cards lie on: only the border shines.
		vec2 e = abs(at.xy) - vec2(7.45, 4.65);
		wet *= mix(.12, 1., smoothstep(-.3, .1, max(e.x, e.y)));
	}
#endif
	vec3 sky = mix(sky_down, sky_up, .5 * n.z + .5), o = sky * flat_;
	for (int i = 0; i < suns; i++) {
		float c = max(dot(n, sun_way[i]), 0.);
		if (c > 0.) o += sun_light[i] * (falls(c) * flat_ + c * wet * gloss(n, v, sun_way[i], a, f0));
	}
	for (int i = 0; i < lamps; i++) {
		vec3 l = lamp_at[i] - at;
		float d = length(l);
		if (d < lamp_reach[i].x) {
			l /= d;
			float c = max(dot(n, l), 0.), q = d / lamp_reach[i].x, w = 1. - q * q * q * q;
			vec3 e = lamp_light[i] * pow(max(d, .01), -lamp_reach[i].y) * w * w;
			if (lamp_reach[i].z > 0.) { float b = arena_time + float(i) * 7.3; e *= 1. + lamp_reach[i].z * (.5 * sin(b * 5.3 + sin(b * 2.1) * 2.) + .3 * sin(b * 9.7) + .4 * sin(b * 1.7)); }
			o += e * (falls(c) * flat_ + c * wet * gloss(n, v, l, max(a, .02), f0));
		}
	}
#ifndef PLAIN
	float edge = 1. - clamp(dot(n, v), 0., 1.);
	o += .25 * smoothstep(.52, .83, edge) * (.35 + .65 * clamp(n.z + .3, 0., 1.)) * (base * .8 + .06) * sky;
#endif
#ifdef SURFACE
	o += embers;
#endif
#ifdef EMIT
#ifdef MAP
	o += emit * t.rgb;
#else
	o += emit;
#endif
#endif
	float far = -VERTEX.z;
	vec3 dark = haze(finish(o, base), far);
#ifdef SHADOWS
	float c = max(dot(n, cast_way), 0.);
	vec3 full = o + cast_light * (falls(c) * flat_ + c * wet * gloss(n, v, cast_way, a, f0));
	shadowed = max(haze(finish(full, base), far) - dark, 0.);
	ALBEDO = vec3(1.);
	SPECULAR = 0.;
	ROUGHNESS = 1.;
	EMISSION = dark;
#else
	ALBEDO = dark;
#endif
#ifdef GLASS
	ALPHA = GLASS * clear;
#endif
}

#ifdef SHADOWS
void light() {
	DIFFUSE_LIGHT += shadowed * ATTENUATION;
}
#endif
