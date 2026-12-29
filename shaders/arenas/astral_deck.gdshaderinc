// The deck: steel plates with seams and pins, worn where people walk round the table. It is polished enough to show the windows.
#include "res://shaders/arenas/astral_room.gdshaderinc"
void surface(vec3 at, vec3 n, vec2 uv, inout vec3 base, inout vec3 glow, inout float rough) {
	const float PLATE = 6.2;
	vec2 g = at.xy / PLATE + .5, cell = floor(g), edge = (.5 - abs(fract(g) - .5)) * PLATE;
	float w = max(fwidth(at.x), fwidth(at.y)), seam = min(edge.x, edge.y), tone = g_hash(cell);
	vec3 c = mix(vec3(.170, .210, .300), vec3(.205, .250, .345), step(.5, tone)) * (.93 + .14 * g_noise(at.xy * .12));
	float path = 1. - smoothstep(2., 4.5, abs(length(max(abs(at.xy) - vec2(5., 3.), 0.)) - 9.5)), worn = path * smoothstep(.40, .62, g_noise(at.xy * .16 + 3.));
	c = mix(c, vec3(.290, .320, .380), .38 * worn);
	float inside = smoothstep(.07, .07 + w, seam);
	c *= mix(.52, 1., inside);
	c *= 1. + .28 * inside * (1. - smoothstep(.2, .2 + w, seam));
	c = mix(c, vec3(.450, .440, .420), 1. - smoothstep(.17, .17 + w, length(edge - .62)));
	base = c;
#if QUALITY > 0
	glow += pow(c, vec3(.74)) * .84 * sunshine(at + n * .06, n);
#endif
#if QUALITY > 1
	vec3 d = normalize(at - seat_eye), r = reflect(d, vec3(0., 0., 1.));
	r.xy += (vec2(g_noise(at.xy * 1.7), g_noise(at.xy * 1.7 + 9.)) - .5) * .035 + (vec2(tone, fract(tone * 7.)) - .5) * .02;
	r = normalize(r);
	float f = .05 + .75 * pow(1. - max(0., -d.z), 3.);
	glow += skylight(r) * outside(at, r, .02) * f * (.55 + .45 * worn) * inside;
#endif
}
