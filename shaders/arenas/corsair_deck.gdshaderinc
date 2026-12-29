// The decks: broad planks of uneven length and colour with open seams, two nails at each end, worn pale down the middle and dark along the sides.
#include "res://shaders/arenas/corsair_ship.gdshaderinc"
uniform float deck_grain = 1.;

void surface(vec3 place, vec3 n, vec2 uv, inout vec3 base, inout vec3 glow, inout float rough) {
	vec2 on = vec2(uv.x, 1. - uv.y);
	const float W = 3.5;
	float row = floor(on.x / W), u = on.x - row * W, fine = max(fwidth(on.x), fwidth(on.y)), far = smoothstep(.18, .8, fine);
	// Each row is laid in stretches of 26, cut once more somewhere inside.
	float run = on.y / 26. + hash1(vec2(row, 3.)), cell = floor(run), v = (run - cell) * 26., cut = 9. + 9. * hash1(vec2(row, cell + 40.)), second = step(cut, v);
	float end = min(v - mix(0., cut, second), mix(cut, 26., second) - v), side = min(u, W - u);
	vec2 key = vec2(row * 2. + second, cell);
	float id = hash1(key), id2 = hash1(key + 31.);
	vec3 c = mix(vec3(.35, .24, .145), vec3(.42, .3, .185), id2);
	c = mix(c, vec3(.31, .2, .115), step(id, .2) * .7);
	c = mix(c, vec3(.4, .325, .245), step(.72, id) * .7);
	vec4 worn = t_noise(on * .055 + 3.), grain = t_noise(vec2(on.y * .11 + id * 50., u * 1.5 + id * 9.));
	c = mix(c, vec3(.5, .385, .265), smoothstep(.45, .75, worn.x) * .4 * (1. - smoothstep(12., 34., abs(on.x)) * .6));
	if (deck_grain > .5) {
	// The grain: long flames, and fine lines that follow them.
	float line = abs(fract(grain.x * 5. + u * .35) - .5) * 2., w = fwidth(grain.x * 5. + u * .35) * 2.;
	c *= 1. - .13 * (1. - smoothstep(.1, .2 + w, line)) * (1. - far);
	c *= .9 + .2 * smoothstep(.4, .62, grain.y);
	// A knot in one plank of four.
	vec2 k = vec2((u - W * .5 - (id2 - .5) * 1.6) * 1.2, (v - 6. - 14. * id) * .55);
	float knot = length(k) + .1 * grain.z;
	c *= 1. - step(.75, fract(id * 7.)) * .3 * (1. - smoothstep(.22, .25 + fine, abs(knot - .18) * 1.3 + .1)) * (1. - far);
	}
	float seam = smoothstep(.05, .13 + fine, side) * smoothstep(.05, .13 + fine, end);
	c *= mix(mix(.36, .72, far), 1., seam);
	// The edge that catches the light.
	c *= 1. + .16 * smoothstep(.3, .14, side) * smoothstep(.1, .14, side) * step(u, W * .5) * (1. - far);
	vec2 nail = vec2(min(abs(u - .55), abs(W - .55 - u)), abs(end - .75));
	c *= mix(1., mix(.3, 1., smoothstep(.09, .13 + fine, length(nail))), 1. - far);
	c *= mix(.52, 1., smoothstep(0., 4.5, ship_half(on.y) - abs(on.x)));
	// Swabbed patches still shine.
	float wet = smoothstep(.6, .72, t_noise(on * vec2(.05, .034) + 9.).y * .75 + worn.w * .25);
	c *= 1. - .2 * wet;
	rough = mix(.82, .4, wet);
	base = c;
}
