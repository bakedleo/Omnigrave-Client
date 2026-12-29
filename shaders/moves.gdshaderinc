#ifndef HAS_MOVES
#define HAS_MOVES
// Motion that loops, from a picture: each thing has three columns (the rows of its matrix), each line of the picture is one moment.
#ifdef MOVES
uniform sampler2D moves : filter_nearest, repeat_disable;
uniform vec2 moves_beat = vec2(120., 10.);

mat4 move_of(float id) {
	float t = mod(arena_time * moves_beat.y, moves_beat.x), k = fract(t);
	int a = int(t), b = (a + 1) % int(moves_beat.x), x = int(id + .5) * 3;
	vec4 r0 = mix(texelFetch(moves, ivec2(x, a), 0), texelFetch(moves, ivec2(x, b), 0), k);
	vec4 r1 = mix(texelFetch(moves, ivec2(x + 1, a), 0), texelFetch(moves, ivec2(x + 1, b), 0), k);
	vec4 r2 = mix(texelFetch(moves, ivec2(x + 2, a), 0), texelFetch(moves, ivec2(x + 2, b), 0), k);
	return transpose(mat4(r0, r1, r2, vec4(0., 0., 0., 1.)));
}
#endif
#endif
