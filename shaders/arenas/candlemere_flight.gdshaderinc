#ifndef FLIGHT
#define FLIGHT
// The way the birds fly, in the place's own measures (arena axes): one closed round through points that are clear of walls, candles, books,
// the table and everybody's eyes. All go the same way at the same speed, each at its own distance, so that they never meet.
const int STOPS = 14;
uniform vec3 stops_[STOPS];
uniform float round_ = 50.; // seconds for one round; 3600 is a multiple of it, because the clock starts again there
uniform float wing_ = 1.;
vec3 flight(float n, float t) {
	float u = fract(t / round_ + n * .2 + .03 * mod(n * n, 3.)) * float(STOPS), f = fract(u);
	int i = int(u) % STOPS;
	vec3 a = stops_[(i + STOPS - 1) % STOPS], b = stops_[i], c = stops_[(i + 1) % STOPS], d = stops_[(i + 2) % STOPS];
	return .5 * (2. * b + f * (c - a + f * (2. * a - 5. * b + 4. * c - d + f * (3. * b - a - 3. * c + d))));
}
#endif
