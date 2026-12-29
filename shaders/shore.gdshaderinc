#ifndef HAS_SHORE
#define HAS_SHORE
// The shape of a lake (src/Arena/Places/Site.cs): how far each point is from land, and where the falls come down.
uniform sampler2D shore : filter_linear, repeat_disable;
uniform vec3 lake = vec3(0., 0., 1.);
uniform vec3 feet[2];

// Units to the nearest land, negative on land; exact from -8 to 32.
float off_shore(vec2 p) { return texture(shore, (p - lake.xy) / lake.z * .5 + .5).r * 40. - 8.; }
#endif
