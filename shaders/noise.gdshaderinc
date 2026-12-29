#ifndef HAS_NOISE
#define HAS_NOISE
// Value noise. The same numbers on every device: no sin() in it.
float g_hash(vec2 p) {
	vec3 q = fract(p.xyx * vec3(.1031, .1030, .0973));
	q += dot(q, q.yzx + 33.33);
	return fract((q.x + q.y) * q.z);
}

float g_noise(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3. - 2. * f);
	return mix(mix(g_hash(i), g_hash(i + vec2(1., 0.)), f.x), mix(g_hash(i + vec2(0., 1.)), g_hash(i + 1.), f.x), f.y);
}

float g_hash3(vec3 p) {
	p = fract(p * .1031);
	p += dot(p, p.zyx + 31.32);
	return fract((p.x + p.y) * p.z);
}

float g_noise3(vec3 p) {
	vec3 i = floor(p), f = fract(p);
	f = f * f * (3. - 2. * f);
	return mix(mix(mix(g_hash3(i), g_hash3(i + vec3(1., 0., 0.)), f.x), mix(g_hash3(i + vec3(0., 1., 0.)), g_hash3(i + vec3(1., 1., 0.)), f.x), f.y),
			mix(mix(g_hash3(i + vec3(0., 0., 1.)), g_hash3(i + vec3(1., 0., 1.)), f.x), mix(g_hash3(i + vec3(0., 1., 1.)), g_hash3(i + vec3(1., 1., 1.)), f.x), f.y), f.z);
}
#endif
