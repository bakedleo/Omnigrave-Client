// People and animals: flat colour in the light, one hard edge, then deep warm shade; a brush mark where cloth shines, a thin bright line on the lit side.
// A figure with a file of its own (Place.Surfaces) gets its markings from void pelt(vec3 at, inout vec3 base), at the place before any motion.
// COLOR.rgb is the root of the colour. CUSTOM0: gloss, bias / 2 + .5, skin, cut / 32. CUSTOM1.x: which motion.
#include "res://shaders/place.gdshaderinc"
#include "res://shaders/moves.gdshaderinc"
#include "res://shaders/noise.gdshaderinc"

uniform vec3 key = vec3(.5, -.45, .74);
uniform vec3 lit = vec3(.93, .87, .8);
uniform vec3 shade = vec3(.47, .37, .41);
#ifdef MAP
uniform sampler2D map : source_color, filter_linear_mipmap;
#endif

varying vec3 at;
varying vec3 own;
varying vec3 face;
varying vec4 kind;

void vertex() {
	own = VERTEX;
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
	at = to_arena((MODEL_MATRIX * vec4(VERTEX, 1.)).xyz);
	face = to_arena(MODEL_NORMAL_MATRIX * NORMAL);
}

void fragment() {
	vec3 n = normalize(face) * (FRONT_FACING ? 1. : -1.), v = normalize(to_arena(CAMERA_POSITION_WORLD) - at), base = COLOR.rgb * COLOR.rgb;
#ifdef MAP
	base *= texture(map, UV).rgb;
#endif
#ifdef SURFACE
	pelt(own, base);
#endif
	float sun = dot(n, key), fray = g_noise3(own * 5. + 7.) - .5, k = sun + (kind.y * 2. - 1.) + fray * .12 - .1, e = fwidth(k) * .7 + .004;
	k = smoothstep(-e, e, k);
	float c = own.z + fray * .12 - kind.w * 32., q = fwidth(c) * .7 + .004;
	if (kind.w < .99) k *= 1. - smoothstep(-q, q, c);
	vec3 dim = shade * mix(vec3(1.), vec3(1.32, 1.08, .9), kind.z), o = mix(base * dim, base * lit, k);
#ifdef LOCKS
	{
		float s = UV.x * LOCKS + (g_noise3(own * 2.6) - .5) * .8, fine = 1. - smoothstep(.25, .7, fwidth(s)), id = floor(s), f = fract(s), tone = g_hash3(vec3(id * .73, id * 1.31, 4.)), w = fwidth(s) + .01;
		float gap = mix(.015, .13, tone) * (.5 + g_noise3(own * 3.1 + id)), line = 1. - smoothstep(gap, gap + w, min(f, 1. - f));
		o *= mix(1., (tone < .34 ? .84 : tone < .72 ? 1. : 1.17) * mix(1., .6, line), fine);
		float hot = dot(n, normalize(key + v)) + (tone - .5) * .09 * fine;
		o += base * .55 * k * smoothstep(.9, .905, hot) * (1. - smoothstep(.972, .977, hot)) * (1. - line);
	}
#endif
	float shines = smoothstep(.88, .97, dot(n, normalize(key + v))), mark = g_noise3(vec3(own.x * 8. + own.z * 5., own.y * 8. + own.z * 2., (own.z - own.x) * 1.3));
	o = mix(o, base * 1.1 + vec3(.09, .085, .07), k * kind.x * shines * smoothstep(.55, .6, mark));
	float edge = 1. - abs(dot(n, v));
	o += (base * .35 + .07) * smoothstep(.74, .79, edge) * smoothstep(.05, .12, sun);
	ALBEDO = o;
}
