// What all effects share: their clock, a little noise, and how a colour is laid on: `add` 1 is light, 0 covers.
uniform float now = 0.;

float hash(vec2 p) { p = fract(p * vec2(123.34, 456.21)); p += dot(p, p + 45.32); return fract(p.x * p.y); }
float mist(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3. - 2. * f);
	return mix(mix(hash(i), hash(i + vec2(1., 0.)), f.x), mix(hash(i + vec2(0., 1.)), hash(i + vec2(1., 1.)), f.x), f.y);
}
float clouds(vec2 p) { return mist(p) * .6 + mist(p * 2.1 + 7.3) * .4; }
float quick(float k) { k = 1. - clamp(k, 0., 1.); return 1. - k * k * k; }
float soft(float k) { k = clamp(k, 0., 1.); return k * k * (3. - 2. * k); }
// Comes within `a`, goes from `b` on.
float stay(float u, float a, float b) { return smoothstep(0., a, u) * (1. - smoothstep(b, 1., u)); }
mat2 turned(float a) { float c = cos(a), s = sin(a); return mat2(vec2(c, s), vec2(-s, c)); }
