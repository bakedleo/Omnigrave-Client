shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled;
#include "res://shaders/arenas/lanternwick_strung.gdshaderinc"
void vertex() { VERTEX = strung(VERTEX, UV.x); }
void fragment() { ALBEDO = vec3(.0648, .0203, .013); }
