shader_type canvas_item;

// The stripes go on from one tile to the next, so they depend on the place in the map and not in what is drawn.
// Distances are in pixels of the map.
const float STRIPE_DISTANCE = 8.0;
const float STRIPE_WIDTH = 2.2;
const float STRIPE_OPACITY = 0.68;

varying vec2 place;

void vertex() {
	place = VERTEX;
}

void fragment() {
	// What is less than half opaque is the inside of the zone, and the rest its edge.
	if (COLOR.a < 0.5) {
		float across = place.x + place.y;
		float distance_to_stripe = abs(fract(across / STRIPE_DISTANCE) - 0.5) * STRIPE_DISTANCE;
		float blur = fwidth(across) * 0.5;
		float stripe = 1.0 - smoothstep(STRIPE_WIDTH * 0.5 - blur, STRIPE_WIDTH * 0.5 + blur, distance_to_stripe);
		COLOR.a = mix(COLOR.a, STRIPE_OPACITY, stripe);
	}
}
