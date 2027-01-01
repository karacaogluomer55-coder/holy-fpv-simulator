shader_type spatial;
render_mode blend_add, depth_draw_never, cull_disabled, unshaded;

// Ultra-soft warm volumetric dust shaft for collapsed Mega-Factory skylights.
// Smooth grazing-angle radial edge fade + vertical top/bottom fade eliminates all hard quad/cone edges.
uniform float beam_opacity : hint_range(0.0, 1.0) = 0.16;
uniform vec3 beam_color : source_color = vec3(1.0, 0.78, 0.45);

void fragment() {
	// Smooth vertical falloff: soft entry at skylight roof (UV.y = 0) & gradual dissipation toward floor (UV.y = 1)
	float top_fade = smoothstep(0.0, 0.24, UV.y);
	float bottom_fade = smoothstep(1.0, 0.50, UV.y);
	float vertical_fade = top_fade * bottom_fade;

	// Grazing-angle silhouette falloff so cone/plane edges dissolve cleanly from every camera angle
	float ndotv = abs(dot(normalize(NORMAL), normalize(VIEW)));
	float edge_fade = pow(clamp(ndotv, 0.0, 1.0), 2.35);

	// Seamless periodic light-shaft striations around circumference (zero UV seam at 0/1)
	float angle = UV.x * 6.2831853;
	float ray_striations = 0.74
		+ 0.16 * sin(angle * 3.0 + UV.y * 1.4)
		+ 0.10 * sin(angle * 7.0 - UV.y * 2.1 + 0.8);

	// Subtle slow drifting dust shimmer inside the sunbeam
	float dust_shimmer = 0.90 + 0.10 * sin(angle * 5.0 + TIME * 0.22) * cos(UV.y * 8.0 - TIME * 0.16);

	// Smooth near-camera dissolution so flying through the shaft never pops across the FPV lens
	float cam_dist = length(VERTEX);
	float near_fade = smoothstep(2.0, 7.5, cam_dist);

	float alpha = clamp(vertical_fade * edge_fade * ray_striations * dust_shimmer * near_fade * beam_opacity, 0.0, 1.0);
	ALBEDO = beam_color;
	ALPHA = alpha;
}
