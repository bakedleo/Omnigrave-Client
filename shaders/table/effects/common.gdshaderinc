// What all effects share: their clock, a little noise, and how a colour is laid on: `add` 1 is light, 0 covers.
uniform float now = 0.;

float hash(vec2 p) { vec3 q = fract(p.xyx * vec3(.1031, .1030, .0973)); q += dot(q, q.yzx + 33.33); return fract((q.x + q.y) * q.z); }
// Noise of slopes, 0 to 1: it has no square cells, however large it is drawn.
vec2 slope(vec2 p) { float a = hash(p) * 6.28318; return vec2(cos(a), sin(a)); }
float mist(vec2 p) {
	vec2 i = floor(p), f = p - i, k = f * f * f * (f * (f * 6. - 15.) + 10.);
	float n = mix(mix(dot(slope(i), f), dot(slope(i + vec2(1., 0.)), f - vec2(1., 0.)), k.x), mix(dot(slope(i + vec2(0., 1.)), f - vec2(0., 1.)), dot(slope(i + 1.), f - 1.), k.x), k.y);
	return clamp(.5 + n * .95, 0., 1.);
}
// Each finer layer is turned, so that none of them lines up.
float clouds(vec2 p) { return mist(p) * .56 + mist(mat2(vec2(1.6, 1.2), vec2(-1.2, 1.6)) * p + 7.3) * .30 + mist(mat2(vec2(1.12, 3.84), vec2(-3.84, 1.12)) * p + 3.1) * .14; }
float quick(float k) { k = 1. - clamp(k, 0., 1.); return 1. - k * k * k; }
float soft(float k) { k = clamp(k, 0., 1.); return k * k * (3. - 2. * k); }
// Comes within `a`, goes from `b` on.
float stay(float u, float a, float b) { return smoothstep(0., a, u) * (1. - smoothstep(b, 1., u)); }
mat2 turned(float a) { float c = cos(a), s = sin(a); return mat2(vec2(c, s), vec2(-s, c)); }
// Drawn the same on the screen but nearer to the eye by `d`, so that nothing it stands on cuts it off.
vec3 nearer(vec3 eye, float d) { return eye * (1. - d / max(length(eye), d + 1.)); }
