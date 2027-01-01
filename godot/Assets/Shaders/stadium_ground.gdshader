shader_type spatial;
render_mode cull_back, diffuse_burley, specular_schlick_ggx;

// 0 = StadiumTurf, 1 = WetAsphalt, 2 = IndustrialConcrete, 3 = DirtTrack, 4 = DarkNeonGrid
uniform int ground_preset = 0;
uniform float world_size_x = 240.0;
uniform float world_size_z = 180.0;
uniform float puddle_wetness : hint_range(0.0, 1.0) = 0.62;
uniform float normal_depth : hint_range(0.0, 2.0) = 1.05;

uniform sampler2D turf_albedo : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D turf_normal : hint_normal, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D turf_roughness : repeat_enable, filter_linear_mipmap_anisotropic;

uniform sampler2D asphalt_albedo : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D asphalt_normal : hint_normal, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D asphalt_roughness : repeat_enable, filter_linear_mipmap_anisotropic;

uniform sampler2D concrete_albedo : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D concrete_normal : hint_normal, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D concrete_roughness : repeat_enable, filter_linear_mipmap_anisotropic;

uniform sampler2D dirt_albedo : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D dirt_normal : hint_normal, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D dirt_roughness : repeat_enable, filter_linear_mipmap_anisotropic;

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

float fbm(vec2 p) {
	float v = 0.0;
	float amp = 0.55;
	for (int i = 0; i < 4; i++) {
		v += amp * value_noise(p);
		p = p * 2.07 + vec2(17.3, 31.7);
		amp *= 0.48;
	}
	return v;
}

float line_mask(float dist, float half_width) {
	return 1.0 - smoothstep(half_width, half_width + 0.07, dist);
}

void fragment() {
	vec2 wp = vec2((UV.x - 0.5) * world_size_x, (UV.y - 0.5) * world_size_z);
	float macro_n = value_noise(wp * 0.045);
	float puddle_field = fbm(wp * 0.055 + vec2(4.1, -2.7)) * 0.72 + value_noise(wp * 0.19) * 0.28;

	vec3 final_albedo = vec3(0.2);
	vec3 final_normal = vec3(0.5, 0.5, 1.0);
	float final_roughness = 0.8;
	float final_specular = 0.45;
	float final_normal_depth = normal_depth;
	vec3 final_emission = vec3(0.0);

	// Inside the active 180m x 120m arena bounds (|x| <= 90, |z| <= 60)
	float inside_arena = step(abs(wp.x), 90.2) * step(abs(wp.y), 60.2);

	if (ground_preset == 0) {
		// 0: StadiumTurf — vibrant stadium grass with mowed bands, crisp white pitch markings & dew sheen
		vec2 uv_t = wp / 5.5;
		vec3 col = texture(turf_albedo, uv_t).rgb;
		vec3 nrm = texture(turf_normal, uv_t).rgb;
		float rgh = texture(turf_roughness, uv_t).r;

		// Alternating mowed grass bands every 10m along X
		float mow_band = step(0.5, fract((wp.x + 90.0) / 20.0));
		col *= mix(vec3(0.92, 0.96, 0.90), vec3(1.06, 1.08, 1.02), mow_band);
		col *= (0.90 + 0.16 * macro_n);

		// Crisp stadium pitch markings inside 172m x 112m inner pitch
		float pitch_x = 84.0;
		float pitch_z = 54.0;
		float in_x = step(abs(wp.x), pitch_x + 0.2);
		float in_z = step(abs(wp.y), pitch_z + 0.2);
		float outer_rect = max(
			line_mask(abs(abs(wp.x) - pitch_x), 0.16) * in_z,
			line_mask(abs(abs(wp.y) - pitch_z), 0.16) * in_x
		);
		float half_line = line_mask(abs(wp.x), 0.14) * in_z;
		float center_circle = line_mask(abs(length(wp) - 14.0), 0.14);
		float center_spot = 1.0 - smoothstep(0.45, 0.60, length(wp));

		// Penalty boxes at East & West ends (|x| in [64, 84], |z| <= 24)
		float pen_z_in = step(abs(wp.y), 24.2);
		float pen_x_in = step(63.8, abs(wp.x)) * step(abs(wp.x), pitch_x + 0.2);
		float pen_box = max(
			line_mask(abs(abs(wp.x) - 64.0), 0.14) * pen_z_in,
			line_mask(abs(abs(wp.y) - 24.0), 0.14) * pen_x_in
		);

		float chalk = clamp(max(max(outer_rect, half_line), max(max(center_circle, center_spot), pen_box)) * inside_arena, 0.0, 1.0);
		col = mix(col, vec3(0.92, 0.94, 0.93), chalk * 0.88);

		// Subtle dew sheen reacting to AtmosphereController puddle_wetness
		float dew = clamp(puddle_wetness * 0.45, 0.0, 0.45);
		final_albedo = col * mix(1.0, 0.86, dew * 0.4);
		final_normal = nrm;
		final_roughness = clamp(mix(rgh * 0.85 + 0.18, 0.42, dew), 0.35, 0.94);
		final_specular = mix(0.36, 0.58, dew);
		final_normal_depth = normal_depth * 0.95;
	} else if (ground_preset == 1) {
		// 1: WetAsphalt — dark reflective motorsport tarmac with dynamic puddles & pit-lane lines
		vec2 uv_a = wp / 6.0;
		vec3 col = texture(asphalt_albedo, uv_a).rgb * vec3(0.84, 0.86, 0.90);
		vec3 nrm = texture(asphalt_normal, uv_a).rgb;
		float rgh = texture(asphalt_roughness, uv_a).r;
		col *= (0.86 + 0.22 * macro_n);

		// Subtle motorsport runway / grid pit markings
		float edge_box = max(
			line_mask(abs(abs(wp.x) - 82.0), 0.16) * step(abs(wp.y), 52.2),
			line_mask(abs(abs(wp.y) - 52.0), 0.16) * step(abs(wp.x), 82.2)
		);
		float center_dash = line_mask(abs(wp.y), 0.12) * step(0.45, fract(wp.x * 0.12)) * step(abs(wp.x), 80.0);
		col = mix(col, vec3(0.84, 0.86, 0.88), clamp(max(edge_box, center_dash) * inside_arena * 0.55, 0.0, 0.65));

		float thresh = mix(1.02, 0.40, clamp(puddle_wetness, 0.0, 1.0));
		float puddle = smoothstep(thresh, thresh + 0.14, puddle_field) * smoothstep(0.02, 0.18, puddle_wetness);
		float damp = smoothstep(thresh - 0.16, thresh + 0.04, puddle_field) * smoothstep(0.02, 0.25, puddle_wetness);

		vec3 wet_col = col * mix(1.0, 0.46, damp * 0.85);
		wet_col = mix(wet_col, wet_col * 0.72 + vec3(0.015, 0.022, 0.032), puddle * 0.55);

		float base_rgh = clamp(rgh * 0.90 + 0.14, 0.36, 0.92);
		float damp_rgh = mix(base_rgh, min(base_rgh, 0.28), damp * 0.78);
		final_albedo = wet_col;
		final_normal = mix(nrm, vec3(0.5, 0.5, 1.0), puddle * 0.95);
		final_roughness = clamp(mix(damp_rgh, 0.028, puddle), 0.025, 0.96);
		final_specular = mix(0.48, 0.88, clamp(damp * 0.4 + puddle * 0.85, 0.0, 1.0));
		final_normal_depth = mix(normal_depth * 1.1, 0.08, puddle);
	} else if (ground_preset == 2) {
		// 2: IndustrialConcrete — poured concrete slabs with crisp 8m expansion seams & damp sheen
		vec2 uv_c = wp / 6.5;
		vec3 col = texture(concrete_albedo, uv_c).rgb * vec3(0.92, 0.91, 0.88);
		vec3 nrm = texture(concrete_normal, uv_c).rgb;
		float rgh = texture(concrete_roughness, uv_c).r;

		float slab_sz = 8.0;
		vec2 slab_id = floor(wp / slab_sz);
		float slab_tone = hash21(slab_id);
		vec2 slab_uv = abs(fract(wp / slab_sz + 0.5) - 0.5) * slab_sz;
		float joint = 1.0 - smoothstep(0.028, 0.075, min(slab_uv.x, slab_uv.y));

		col *= (0.85 + 0.18 * macro_n + 0.10 * slab_tone);
		col = mix(col, vec3(0.12, 0.12, 0.13), joint * 0.74);

		// Safety perimeter framing stripe
		float frame_line = max(
			line_mask(abs(abs(wp.x) - 85.0), 0.18) * step(abs(wp.y), 55.2),
			line_mask(abs(abs(wp.y) - 55.0), 0.18) * step(abs(wp.x), 85.2)
		);
		col = mix(col, vec3(0.82, 0.66, 0.24), frame_line * inside_arena * 0.68);

		float thresh = mix(1.06, 0.50, clamp(puddle_wetness, 0.0, 1.0));
		float puddle = smoothstep(thresh, thresh + 0.15, puddle_field) * smoothstep(0.05, 0.25, puddle_wetness) * 0.75;
		final_albedo = col * mix(1.0, 0.58, puddle * 0.75);
		final_normal = mix(nrm, vec3(0.5, 0.5, 1.0), puddle * 0.88);
		final_roughness = clamp(mix(clamp(rgh * 0.88 + 0.18, 0.44, 0.94), 0.08, puddle), 0.06, 0.96);
		final_specular = mix(0.42, 0.76, puddle);
		final_normal_depth = mix(normal_depth * 1.05, 0.15, puddle);
	} else if (ground_preset == 3) {
		// 3: DirtTrack — compacted stadium rally gravel & dirt with subtle racing oval groove
		vec2 uv_d = wp / 5.5;
		vec3 col = texture(dirt_albedo, uv_d).rgb * vec3(0.96, 0.89, 0.80);
		vec3 nrm = texture(dirt_normal, uv_d).rgb;
		float rgh = texture(dirt_roughness, uv_d).r;

		// Subtle compacted racing oval groove
		vec2 oval_p = vec2(wp.x / 62.0, wp.y / 38.0);
		float oval_ring = exp(-pow((length(oval_p) - 1.0) * 4.5, 2.0));
		col *= (0.86 + 0.22 * macro_n);
		col = mix(col, col * vec3(0.76, 0.70, 0.64), oval_ring * 0.55);

		float damp = clamp(puddle_wetness * 0.55, 0.0, 0.55) * smoothstep(0.46, 0.78, puddle_field);
		final_albedo = col * mix(1.0, 0.62, damp);
		final_normal = mix(nrm, vec3(0.5, 0.5, 1.0), damp * 0.55);
		final_roughness = clamp(mix(clamp(rgh * 0.92 + 0.15, 0.62, 0.98), 0.22, damp), 0.18, 0.98);
		final_specular = mix(0.32, 0.65, damp);
		final_normal_depth = mix(normal_depth * 1.25, 0.35, damp);
	} else {
		// 4: DarkNeonGrid — mirror-dark wet motorsport tarmac + glowing cyan/M-blue grid lines
		vec2 uv_n = wp / 7.0;
		vec3 nrm = texture(asphalt_normal, uv_n).rgb;
		float rgh = texture(asphalt_roughness, uv_n).r;

		vec3 base_tarmac = vec3(0.022, 0.028, 0.042) * (0.82 + 0.30 * macro_n);
		float puddle = smoothstep(0.42, 0.62, puddle_field) * clamp(0.45 + puddle_wetness * 0.55, 0.0, 1.0);

		// Crisp 10m major grid & 2.5m minor grid
		vec2 maj_uv = abs(fract(wp / 10.0 + 0.5) - 0.5) * 10.0;
		float maj_line = 1.0 - smoothstep(0.045, 0.11, min(maj_uv.x, maj_uv.y));

		vec2 min_uv = abs(fract(wp / 2.5 + 0.5) - 0.5) * 2.5;
		float min_line = 1.0 - smoothstep(0.018, 0.045, min(min_uv.x, min_uv.y));

		// Center X/Z axis & perimeter neon frame
		float axis_line = max(line_mask(abs(wp.x), 0.11), line_mask(abs(wp.y), 0.11));
		float border_line = max(
			line_mask(abs(abs(wp.x) - 86.0), 0.18) * step(abs(wp.y), 56.2),
			line_mask(abs(abs(wp.y) - 56.0), 0.18) * step(abs(wp.x), 86.2)
		);

		vec3 cyan_col = vec3(0.0, 0.90, 1.0);
		vec3 mblue_col = vec3(0.11, 0.41, 0.83);
		vec3 mred_col = vec3(0.89, 0.15, 0.09);

		vec3 grid_emissive = (mblue_col * min_line * 0.42)
			+ (cyan_col * maj_line * 1.45)
			+ (mred_col * axis_line * 1.35)
			+ (cyan_col * border_line * 2.2);
		grid_emissive *= inside_arena;

		final_albedo = base_tarmac + grid_emissive * 0.12;
		final_normal = mix(nrm, vec3(0.5, 0.5, 1.0), 0.55 + puddle * 0.42);
		final_roughness = clamp(mix(clamp(rgh * 0.25 + 0.09, 0.08, 0.26), 0.025, puddle), 0.025, 0.30);
		final_specular = 0.88;
		final_normal_depth = mix(0.35, 0.06, puddle);
		final_emission = grid_emissive;
	}

	ALBEDO = final_albedo;
	NORMAL_MAP = final_normal;
	NORMAL_MAP_DEPTH = final_normal_depth;
	ROUGHNESS = final_roughness;
	SPECULAR = final_specular;
	METALLIC = 0.0;
	EMISSION = final_emission;
}
