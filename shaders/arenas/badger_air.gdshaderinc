// What hangs and moves in the air of the Drowsy Badger, indoors and out: one kind for each word defined.
// Each instance: its place is the origin, INSTANCE_CUSTOM four numbers of its own.
#include "res://shaders/place.gdshaderinc"
#include "res://shaders/noise.gdshaderinc"
uniform vec3 tone : source_color = vec3(1.);
uniform float power = 1.;
uniform float level = 16.;
uniform float fine = .00062;
varying vec2 on;
varying float k;
varying vec4 own;
varying vec3 at;

// A ribbon along a line, turned to the eye. `y` from 0 at `a` to 1 at `b`.
vec3 ribbon(vec3 eye, vec3 a, vec3 b, float x, float y, float wide) {
	vec3 p = mix(a, b, y), side = cross(b - a, p - eye);
	return p + normalize(side + 1e-6) * x * wide;
}
float fire(float t) { return 1. + .07 * sin(t * 7.1) + .05 * sin(t * 12.3 + 1.) + .06 * sin(t * 3.1); }

void vertex() {
	vec3 home = to_arena(MODEL_MATRIX[3].xyz), eye = to_arena(CAMERA_POSITION_WORLD), p = home;
	on = VERTEX.xy * 2.;
	own = INSTANCE_CUSTOM;
	k = 1.;
	vec3 right = to_arena(INV_VIEW_MATRIX[0].xyz), up = to_arena(INV_VIEW_MATRIX[1].xyz);
#ifdef RAIN
	// own: its phase, how far it falls, its length, how many falls a second.
	{
		float f = fract(arena_time * own.w + own.x), z = own.y * (1. - f);
		vec3 lean = vec3(.13, -.05, 1.);
		vec3 a = home + vec3(lean.xy * (z - level), z), b = a + lean * own.z;
		float far = length(a - eye);
		p = ribbon(eye, a, b, on.x, on.y * .5 + .5, max(.012 * own.z, far * fine));
		k = smoothstep(0., .06, f) * smoothstep(1., .97, f) * (1. - smoothstep(70., 170., far));
	}
#endif
#ifdef SPLASH
	// own: phase, size, falls a second (the same as the drop it belongs to), 0. A crown that opens flat on the ground.
	{
		float f = fract(arena_time * own.z + own.x) / own.z;
		k = max(0., 1. - f / .42);
		p = home + vec3(on * own.y * (.25 + 1.6 * f), .01);
	}
#endif
#ifdef EMBER
	// own: phase, reach, size, falls a second. Up on the draught, then out.
	{
		float f = fract(arena_time * own.w + own.x), n = floor(arena_time * own.w + own.x), r = fract(own.x * 91.7 + n * .618);
		vec3 q = home + vec3((r - .5) * 1.6 + (g_noise(vec2(f * 3. + r * 9., n)) - .5) * 2.2 * f + own.y * .16 * f * f, (fract(r * 7.) - .5) * 3. + (g_noise(vec2(f * 3., r * 17. + n)) - .5) * 2.4 * f, f * own.y);
		p = q + (right * on.x + up * on.y) * own.z * (1. - .6 * f);
		k = smoothstep(0., .06, f) * smoothstep(1., .55, f) * (.75 + .25 * sin(arena_time * 9. + r * 40.));
	}
#endif
#ifdef STEAM
	// own: phase, height, width, strength.
	{
		float y = on.y * .5 + .5;
		p = ribbon(eye, home, home + vec3(0., 0., own.y), on.x, y, own.z * (.45 + .8 * y));
		p += vec3(right.xy, 0.) * (sin(arena_time * .7 + own.x * 6.3 + y * 3.) * .35 * y * own.z);
	}
#endif
#ifdef SHAFT
	// own: height of the window's foot over the floor, width, strength, phase. It runs from the window down to the floor.
	{
		vec3 way = vec3(190., -60., -120.) / 120.;
		p = ribbon(eye, home, home + way * own.x, on.x, on.y * .5 + .5, own.y);
	}
#endif
#ifdef DUST
	// own: three phases, size. It drifts in the light of a shaft.
	{
		vec3 way = vec3(190., -60., -120.) / 120.;
		float t = arena_time * .05;
		vec3 q = home + way * (fract(own.x + t * .3) * 15.) + vec3(sin(t * 5. + own.y * 6.3), cos(t * 4. + own.z * 6.3), sin(t * 6. + own.x * 6.3)) * 1.7;
		p = q + (right * on.x + up * on.y) * own.w;
		k = smoothstep(0., .1, fract(own.x + t * .3)) * smoothstep(1., .8, fract(own.x + t * .3)) * (.5 + .5 * sin(arena_time * (.5 + own.y) + own.z * 20.));
	}
#endif
#ifdef POOL
	// own: radius, phase, 1 when it burns like the hearth. Light that lies on something flat.
	p = home + vec3(on * own.x, 0.);
	k = own.z > .5 ? fire(arena_time) : 1. + .06 * sin(arena_time * 3.4 + own.y * 9.) + .04 * sin(arena_time * 7.7 + own.y * 5.);
#endif
#ifdef HALO
	// own: radius, phase, 1 when it burns like the hearth.
	p = home + (right * on.x + up * on.y) * own.x;
	k = own.z > .5 ? fire(arena_time) : 1. + .05 * sin(arena_time * 2.3 + own.y * 9.);
#endif
#ifdef DROP
	// own: how high it falls from, seconds between, phase, size. Its own way down, then the crown it throws up.
	{
		float u = mod(arena_time + own.z, own.y), z = own.x - 39. * u * u;
		vec3 q = home + vec3(0., 0., max(0., z));
		float s = own.w;
		if (z <= 0.) {
			float w = u - sqrt(own.x / 39.);
			float a = float(INSTANCE_ID % 6) * 1.047 + own.z;
			q = home + vec3(vec2(cos(a), sin(a)) * w * (1.4 + .3 * sin(a * 5.)), 5.2 * w - 14. * w * w);
			s *= w > .37 ? 0. : .5;
		} else if (INSTANCE_ID % 6 > 0) s = 0.;
		p = q + right * on.x * s + up * on.y * s * (z > 0. ? 2.1 : 1.);
	}
#endif
#ifdef MIST
	// own: width, height, phase, strength. A low bank that drifts.
	p = home + vec3(sin(arena_time * .05 + own.z * 6.3) * own.x * .3, 0., 0.) + right * on.x * own.x + vec3(0., 0., 1.) * (on.y * .5 + .5) * own.y;
#endif
#ifdef FLY
	// own: phase, second phase, how far it roams, size. A firefly.
	{
		float t = arena_time * .22 + own.x * 40.;
		p = home + vec3(sin(t * 1.3 + own.y * 9.) + .4 * sin(t * 3.1), cos(t * 1.1 + own.x * 7.) + .4 * cos(t * 2.7), .35 * sin(t * 2.3 + own.y * 5.)) * own.z + (right * on.x + up * on.y) * own.w;
		k = pow(max(0., sin(arena_time * (.8 + .5 * own.y) + own.x * 50.)), 3.);
	}
#endif
	at = p;
	VERTEX = to_godot(p);
	MODELVIEW_MATRIX = VIEW_MATRIX;
}

void fragment() {
	float r = length(on), a = 0.;
	vec3 c = tone;
#ifdef RAIN
	a = (1. - smoothstep(.2, 1., abs(on.x))) * smoothstep(-1., -.2, -on.y) * smoothstep(-1., -.8, on.y) * k;
#endif
#ifdef SPLASH
	a = k * smoothstep(.72, .84, r) * (1. - smoothstep(.88, 1., r));
#endif
#if defined(EMBER) || defined(FLY)
	a = ((1. - smoothstep(.18, .3, r)) + .4 * pow(max(0., 1. - r), 2.)) * k;
	c = mix(tone, vec3(1.), .6 * (1. - smoothstep(.0, .3, r)));
#endif
#ifdef STEAM
	{
		float y = on.y * .5 + .5, t = arena_time * .33 + own.x * 7.;
		float n = g_noise(vec2(on.x * 1.7 + own.x * 13., y * 4.2 - t * 2.1)) * .65 + g_noise(vec2(on.x * 3.6 - own.x * 7., y * 8. - t * 3.7)) * .35;
		a = smoothstep(.46, .6, n + .16 * (1. - abs(on.x) * 1.6)) * (1. - smoothstep(.35, .95, abs(on.x))) * smoothstep(0., .1, y) * pow(1. - y, 1.4) * own.w;
	}
#endif
#ifdef SHAFT
	{
		float y = on.y * .5 + .5, drift = g_noise(vec2(on.x * 1.6 + own.w * 9. + arena_time * .05, y * 2. - arena_time * .03));
		a = pow(max(0., 1. - abs(on.x)), 1.3) * smoothstep(0., .05, y) * (1. - y * .8) * (.65 + .7 * drift) * own.z;
	}
#endif
#ifdef DUST
	a = (1. - smoothstep(.3, 1., r)) * k;
#endif
#if defined(POOL) || defined(HALO)
	{ float q = max(0., 1. - r); a = q * q * (1.6 - .6 * q) * k; }
#endif
#ifdef DROP
	a = 1. - smoothstep(.7, .95, r);
	c = mix(tone * .62, vec3(1.), smoothstep(.5, .1, length(on - vec2(-.3, .35))));
#endif
#ifdef MIST
	{
		float n = g_noise(vec2((at.x + at.y) * .45, at.z * 1.6) * .6 / own.y + vec2(arena_time * .05, own.z * 7.)) * .6 + g_noise(vec2((at.x - at.y) * .5, at.z * 1.8) * 1.2 / own.y - vec2(arena_time * .07, 0.)) * .4;
		a = smoothstep(.25, .75, n) * smoothstep(1., .3, abs(on.x)) * smoothstep(-1., -.4, on.y) * smoothstep(1., -.3, on.y) * own.w;
	}
#endif
	ALBEDO = c;
	ALPHA = clamp(a * power, 0., 1.);
}
