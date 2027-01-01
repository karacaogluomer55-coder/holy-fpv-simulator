shader_type spatial;
render_mode cull_back, diffuse_burley, specular_schlick_ggx;

uniform sampler2D asphalt_albedo : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D asphalt_normal : hint_normal, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D asphalt_roughness : repeat_enable, filter_linear_mipmap_anisotropic;

uniform sampler2D outskirt_albedo : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D outskirt_normal : hint_normal, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D outskirt_roughness : repeat_enable, filter_linear_mipmap_anisotropic;

uniform float world_size = 260.0;
uniform float tile_size = 6.5;
uniform float outskirt_tile_size = 8.0;
uniform float slab_size = 8.0;
uniform float puddle_wetness : hint_range(0.0, 1.0) = 0.62;
uniform float normal_depth : hint_range(0.0, 2.0) = 1.15;
uniform vec4 asphalt_tint : source_color = vec4(0.86, 0.87, 0.90, 1.0);
uniform vec4 concrete_apron_tint : source_color = vec4(0.76, 0.74, 0.70, 1.0);
uniform vec4 outskirt_tint : source_color = vec4(0.78, 0.72, 0.64, 1.0);
uniform vec4 joint_color : source_color = vec4(0.11, 0.11, 0.12, 1.0);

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
	float amp = 0.62;
	for (int i = 0; i < 2; i++) {
		v += amp * value_noise(p);
		p = p * 2.07 + vec2(17.3, 31.7);
		amp *= 0.45;
	}
	return v;
}

void fragment() {
	vec2 wp = (UV - vec2(0.5)) * world_size;
	vec2 asphalt_uv = wp / tile_size;
	vec2 outskirt_uv = wp / outskirt_tile_size;

	// Sample 1024px seamless PBR wet cracked asphalt; only sample dirt outskirts near perimeter
	vec3 a_col = texture(asphalt_albedo, asphalt_uv).rgb * asphalt_tint.rgb;
	vec3 a_nrm = texture(asphalt_normal, asphalt_uv).rgb;
	float a_rgh = texture(asphalt_roughness, asphalt_uv).r;

	float yard_dist = max(abs(wp.x), abs(wp.y));
	float outskirt_blend = smoothstep(70.0, 102.0, yard_dist);

	vec3 o_col = a_col;
	vec3 o_nrm = a_nrm;
	float o_rgh = a_rgh;
	if (outskirt_blend > 0.002) {
		o_col = texture(outskirt_albedo, outskirt_uv).rgb * outskirt_tint.rgb;
		o_nrm = texture(outskirt_normal, outskirt_uv).rgb;
		o_rgh = texture(outskirt_roughness, outskirt_uv).r;
	}

	// Macro variation + concrete expansion slab grid across the active industrial yard
	float macro_n = value_noise(wp * 0.048);
	float detail_n = value_noise(wp * 0.34);
	vec2 slab_id = floor(wp / slab_size);
	float slab_tone = hash21(slab_id);

	vec2 slab_uv = abs(fract(wp / slab_size + 0.5) - 0.5) * slab_size;
	float edge_dist = min(slab_uv.x, slab_uv.y);
	float joint_mask = 1.0 - smoothstep(0.032, 0.080, edge_dist);

	// Blend concrete apron tint around factory perimeter & launch straight
	float apron_x = 1.0 - smoothstep(26.0, 42.0, abs(wp.x));
	float apron_z = smoothstep(-74.0, -58.0, wp.y) * (1.0 - smoothstep(24.0, 42.0, wp.y));
	float apron_mask = clamp(apron_x * apron_z * 0.42, 0.0, 0.45);
	vec3 yard_col = mix(a_col, a_col * concrete_apron_tint.rgb * 1.32, apron_mask);
	yard_col *= (0.86 + 0.20 * macro_n + 0.10 * slab_tone);

	// Crisp weathered expansion joints on the active yard
	yard_col = mix(yard_col, joint_color.rgb, joint_mask * (1.0 - outskirt_blend * 0.9) * 0.72);

	// Worn painted industrial runway/lane markings along the launchpad -> factory straight
	float lane_x = abs(abs(wp.x) - 6.0);
	float in_straight = step(-26.0, wp.y) * step(wp.y, 26.0);
	float dash = step(0.32, fract(wp.y * 0.25));
	float paint_wear = smoothstep(0.25, 0.78, detail_n);
	float lane_line = (1.0 - smoothstep(0.07, 0.13, lane_x)) * in_straight * dash * 0.56 * paint_wear;
	// Subtle hazard edge stripe outside factory drive-in bay
	float bay_line_z = abs(wp.y + 25.5);
	float in_bay_x = step(-9.0, wp.x) * step(wp.x, 9.0);
	float bay_stripe = (1.0 - smoothstep(0.14, 0.22, bay_line_z)) * in_bay_x * step(0.45, fract(wp.x * 0.8)) * 0.50 * paint_wear;
	yard_col = mix(yard_col, vec3(0.78, 0.69, 0.44), clamp(lane_line + bay_stripe, 0.0, 0.65));

	// Dynamic rainwater puddle reflection zones (stronger in low-lying pockets across the asphalt yard)
	float puddle_field = fbm(wp * 0.052 + vec2(3.7, -5.1)) * 0.74 + value_noise(wp * 0.18) * 0.26;
	// Slight dip bias along main straight & container yard so pilots immediately see sky/gate reflections
	float puddle_threshold = mix(1.05, 0.42, clamp(puddle_wetness, 0.0, 1.0));
	float raw_puddle = smoothstep(puddle_threshold, puddle_threshold + 0.14, puddle_field);
	float damp_halo = smoothstep(puddle_threshold - 0.14, puddle_threshold + 0.04, puddle_field);
	// Suppress standing water inside the outskirts dirt and directly under the raised launchpad
	float pad_keepout = smoothstep(2.4, 4.6, length(wp - vec2(0.0, 20.0)));
	float yard_water_zone = (1.0 - outskirt_blend) * pad_keepout;
	float puddle_mask = clamp(raw_puddle * yard_water_zone * smoothstep(0.02, 0.18, puddle_wetness), 0.0, 1.0);
	float damp_mask = clamp(damp_halo * yard_water_zone * smoothstep(0.02, 0.25, puddle_wetness), 0.0, 1.0);

	// Blend yard asphalt with dirt outskirts
	vec3 base_col = mix(yard_col, o_col * (0.86 + 0.24 * macro_n), outskirt_blend);
	vec3 base_nrm = mix(a_nrm, o_nrm, outskirt_blend);
	float base_rgh = mix(clamp(a_rgh * 0.92 + 0.14, 0.38, 0.92), clamp(o_rgh * 0.95 + 0.12, 0.65, 0.98), outskirt_blend);

	// Wet asphalt darkens realistically (porosity absorption) & standing water flattens normal -> mirror reflection
	vec3 wet_col = base_col * mix(1.0, 0.46, damp_mask * 0.85);
	wet_col = mix(wet_col, wet_col * 0.72 + vec3(0.015, 0.020, 0.028), puddle_mask * 0.55);

	vec3 final_nrm = mix(base_nrm, vec3(0.5, 0.5, 1.0), puddle_mask * 0.95);
	float damp_rgh = mix(base_rgh, min(base_rgh, 0.30), damp_mask * 0.75);
	float final_rgh = mix(damp_rgh, 0.03, puddle_mask);
	float final_spec = mix(0.46, 0.85, clamp(damp_mask * 0.4 + puddle_mask * 0.85, 0.0, 1.0));

	ALBEDO = wet_col;
	NORMAL_MAP = final_nrm;
	NORMAL_MAP_DEPTH = mix(normal_depth, 0.08, puddle_mask);
	ROUGHNESS = clamp(final_rgh, 0.025, 0.98);
	SPECULAR = final_spec;
	METALLIC = 0.0;
}
