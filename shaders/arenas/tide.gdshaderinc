#ifndef HAS_TIDE
#define HAS_TIDE
// Noise read from two small pictures (src/Arena/Places/Tide.cs): as good as worked out and far cheaper on a phone. Both repeat every 16 cells.
uniform sampler2D tide_noise : filter_linear_mipmap, repeat_enable;
uniform sampler2D tide_cells : filter_linear_mipmap, repeat_enable;

vec4 t_noise(vec2 p) { return texture(tide_noise, p * .0625); }
// x: to the wall between two cells, y: to the nearest middle, zw: slope of small ripples.
vec4 t_cells(vec2 p) { return texture(tide_cells, p * .0625); }

// The net of light that waves throw on what lies under them: 0 to 1, clean lines that part and meet.
float t_net(vec2 p) {
	vec4 w = t_noise(p * .8 + vec2(arena_time * .13, -arena_time * .05)), u = t_noise(p * .8 + vec2(7. - arena_time * .11, 3.));
	vec2 q = p + 1.1 * vec2(w.x, u.y);
	float a = abs(t_noise(q + arena_time * .09).z - .5), b = abs(t_noise(q * 1.3 + vec2(11., 4.) - arena_time * .1).w - .5), f = fwidth(q.x) + fwidth(q.y), e = f * .5;
	float net = max(1. - smoothstep(.03, .055 + e, a), .8 * (1. - smoothstep(.026, .05 + e, b)));
	return mix(net, .2, smoothstep(.35, 1.6, f));
}
#endif
