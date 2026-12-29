// Painted plates and pipes: one clean colour that changes a little over its length, and the sun that walks through the room.
#include "res://shaders/arenas/astral_room.gdshaderinc"
void surface(vec3 at, vec3 n, vec2 uv, inout vec3 base, inout vec3 glow, inout float rough) {
	base *= .93 + .14 * g_noise(at.xy * .13 + at.z * .17);
#if QUALITY > 0
	glow += pow(base, vec3(.74)) * .84 * sunshine(at + n * .06, n);
#endif
}
