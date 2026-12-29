// Its fins: fine rays, pale at the edge.
void pelt(vec3 p, inout vec3 base) {
	base = mix(vec3(.939, .376, .065), vec3(1., .76, .48), .5 + .5 * sin(atan(p.z + .02, p.x - .4) * 60.) * .6);
}
