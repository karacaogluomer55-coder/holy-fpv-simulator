shader_type spatial;
render_mode cull_back, diffuse_burley, specular_schlick_ggx;

uniform vec4 concrete_light : source_color = vec4(0.46, 0.44, 0.41, 1.0);
uniform vec4 concrete_dark : source_color = vec4(0.32, 0.31, 0.29, 1.0);
uniform vec4 gravel_tint : source_color = vec4(0.38, 0.34, 0.29, 1.0);
uniform vec4 joint_color : source_color = vec4(0.16, 0.16, 0.15, 1.0);
uniform float world_size = 260.0;
uniform float slab_size = 8.0;

float hash21(vec2 p) {
	p = fract(p * vec2(234.34, 435.345));
	p += dot(p, p + 34.23);
	return fract(p.x * p.y);
}

float value_noise(vec2 p) {
	vec2 i = floor(p);
	vec2 f = fract(p);
	vec2 u = f * f * (3.0 - 2.0 * f);
	float a = hash21(i);
	float b = hash21(i + vec2(1.0, 0.0));
	float c = hash21(i + vec2(0.0, 1.0));
	float d = hash21(i + vec2(1.0, 1.0));
	return mix(mix(a, b, u.x), mix(c, d, u.x), u.y);
}

void fragment() {
	vec2 wp = (UV - vec2(0.5)) * world_size;

	// Broad weathered concrete variation + dusty gravel outskirts outside the active yard
	float macro_n = value_noise(wp * 0.055);
	float mid_n = value_noise(wp * 0.28);
	float grain = value_noise(wp * 2.4);

	// Per-slab tone shift for realistic poured industrial concrete apron
	vec2 slab_id = floor(wp / slab_size);
	float slab_tone = hash21(slab_id);

	// Expansion joint grooves every 8m
	vec2 slab_uv = abs(fract(wp / slab_size + 0.5) - 0.5) * slab_size;
	float edge_dist = min(slab_uv.x, slab_uv.y);
	float joint_mask = 1.0 - smoothstep(0.035, 0.085, edge_dist);

	// Transition to dusty compacted gravel/concrete beyond yard perimeter (~85m)
	float yard_dist = max(abs(wp.x), abs(wp.y));
	float outskirt_blend = smoothstep(72.0, 105.0, yard_dist);

	vec3 concrete_col = mix(concrete_dark.rgb, concrete_light.rgb, clamp(macro_n * 0.55 + slab_tone * 0.28 + mid_n * 0.17, 0.0, 1.0));
	concrete_col *= (0.91 + 0.16 * grain);
	concrete_col = mix(concrete_col, joint_color.rgb, joint_mask * (1.0 - outskirt_blend * 0.85) * 0.78);

	// Subtle painted industrial yard lane markings near the main launch/factory straight
	float lane_x = abs(abs(wp.x) - 6.0);
	float in_straight = step(-26.0, wp.y) * step(wp.y, 26.0);
	float dash = step(0.35, fract(wp.y * 0.25));
	float lane_line = (1.0 - smoothstep(0.07, 0.13, lane_x)) * in_straight * dash * 0.45;
	concrete_col = mix(concrete_col, vec3(0.74, 0.68, 0.48), lane_line);

	vec3 final_col = mix(concrete_col, gravel_tint.rgb * (0.82 + 0.34 * grain), outskirt_blend);

	ALBEDO = final_col;
	ROUGHNESS = clamp(0.86 + (0.10 * grain) - (0.06 * macro_n), 0.72, 0.98);
	METALLIC = 0.0;
}
