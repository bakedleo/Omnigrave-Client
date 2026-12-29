#ifndef FLIGHT
#define FLIGHT
// The way each bird flies, in the place's own measures (arena axes): wide loops round the table and never over it.
uniform vec4 ring_ = vec4(27., 25., 22., 4.); // half its width and depth, how high, how much it rises and falls
uniform float speed_ = .16;
uniform float wing_ = 1.;
vec3 flight(float n, float t) {
	float a = t * speed_ * (.8 + .13 * mod(n, 4.)) * (mod(n, 2.) < .5 ? 1. : -1.) + n * 2.4, r = 1. + .16 * sin(a * 2.3 + n);
	return vec3(cos(a) * ring_.x * r, sin(a) * ring_.y * r, ring_.z + ring_.w * sin(a * 3.1 + n * 1.7) + 1.3 * mod(n, 3.));
}
#endif
