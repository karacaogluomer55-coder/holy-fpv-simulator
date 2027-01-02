shader_type spatial;
render_mode cull_back, diffuse_burley, specular_schlick_ggx;

uniform sampler2D asphalt_albedo : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D asphalt_normal : hint_normal, repeat_enable, filter_linear_mipmap;
uniform sampler2D asphalt_roughness : repeat_enable, filter_linear_mipmap;

uniform sampler2D patched_concrete_albedo : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D patched_concrete_normal : hint_normal, repeat_enable, filter_linear_mipmap;
uniform sampler2D patched_concrete_roughness : repeat_enable, filter_linear_mipmap;

uniform sampler2D gravel_rally_albedo : source_color, repeat_enable, filter_linear_mipmap_anisotropic;
uniform sampler2D gravel_rally_normal : hint_normal, repeat_enable, filter_linear_mipmap;
uniform sampler2D gravel_rally_roughness : repeat_enable, filter_linear_mipmap;

uniform sampler2D outskirt_albedo : source_color, repeat_enable, filter_linear_mipmap;
uniform sampler2D outskirt_normal : hint_normal, repeat_enable, filter_linear_mipmap;
uniform sampler2D outskirt_roughness : repeat_enable, filter_linear_mipmap;

uniform float world_size = 260.0;
uniform float tile_size = 6.5;
uniform float concrete_tile_size = 7.5;
uniform float gravel_tile_size = 7.0;
uniform float outskirt_tile_size = 9.5;
uniform float slab_size = 8.0;
uniform float puddle_wetness : hint_range(0.0, 1.0) = 0.62;
uniform float normal_depth : hint_range(0.0, 2.0) = 1.15;
uniform vec4 asphalt_tint : source_color = vec4(0.86, 0.87, 0.90, 1.0);
uniform vec4 concrete_apron_tint : source_color = vec4(0.92, 0.90, 0.86, 1.0);
uniform vec4 gravel_rally_tint : source_color = vec4(0.90, 0.86, 0.80, 1.0);
uniform vec4 outskirt_tint : source_color = vec4(0.76, 0.70, 0.62, 1.0);
uniform vec4 joint_color : source_color = vec4(0.11, 0.11, 0.12, 1.0);

// 37-degree rotation matrix for fast Vega-8-friendly dual-scale albedo anti-tiling
const mat2 ROT37 = mat2(vec2(0.7986355, -0.6018150), vec2(0.6018150, 0.7986355));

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

// Fast 4-tap anti-tiled zone lookup (2-tap rotated albedo + 1-tap normal + 1-tap roughness)
void sample_zone_primary(
	sampler2D alb_tex,
	sampler2D nrm_tex,
	sampler2D rgh_tex,
	vec2 wp,
	float scale_m,
	float blend_t,
	out vec3 out_col,
	out vec3 out_nrm,
	out float out_rgh
) {
	vec2 uv_a = wp / scale_m;
	vec3 col_a = texture(alb_tex, uv_a).rgb;
	if (blend_t > 0.06 && blend_t < 0.94) {
		vec2 uv_b = (ROT37 * (wp + vec2(31.7, -19.3))) / (scale_m * 1.73);
		out_col = mix(col_a, texture(alb_tex, uv_b).rgb, blend_t);
	} else if (blend_t >= 0.94) {
		vec2 uv_b = (ROT37 * (wp + vec2(31.7, -19.3))) / (scale_m * 1.73);
		out_col = texture(alb_tex, uv_b).rgb;
	} else {
		out_col = col_a;
	}
	out_nrm = texture(nrm_tex, uv_a).rgb;
	out_rgh = texture(rgh_tex, uv_a).r;
}

// Helper for crisp axis-aligned rectangle mask in world XZ
float rect_mask(vec2 p, vec2 center, vec2 half_size, float feather) {
	vec2 d = abs(p - center) - half_size;
	float dist = max(d.x, d.y);
	return 1.0 - smoothstep(0.0, feather, dist);
}

// Branch-guarded curved twin tire drift arcs (skips atan on ~97% of pixels)
float skid_arc_mask(vec2 wp, vec2 pivot, float radius, float ang_min, float ang_max, float detail_n) {
	vec2 rel = wp - pivot;
	float r = length(rel);
	if (abs(r - radius) > 1.15) {
		return 0.0;
	}
	float ang = atan(rel.y, rel.x);
	float in_arc = smoothstep(ang_min - 0.14, ang_min + 0.08, ang) * (1.0 - smoothstep(ang_max - 0.08, ang_max + 0.14, ang));
	float track_a = 1.0 - smoothstep(0.10, 0.24, abs(r - (radius - 0.85)));
	float track_b = 1.0 - smoothstep(0.10, 0.24, abs(r - (radius + 0.85)));
	return max(track_a, track_b) * in_arc * smoothstep(0.22, 0.72, detail_n);
}

// Helper for industrial recessed storm-drain grate decal (branch-guarded)
void drain_grate_mask(vec2 wp, vec2 center, inout float slot_mask, inout float rim_mask) {
	vec2 d = abs(wp - center);
	if (d.x > 0.85 || d.y > 0.56) {
		return;
	}
	vec2 hs = vec2(0.70, 0.42);
	float outer = 1.0 - smoothstep(0.0, 0.04, max(d.x - (hs.x + 0.09), d.y - (hs.y + 0.09)));
	float inner = 1.0 - smoothstep(0.0, 0.025, max(d.x - hs.x, d.y - hs.y));
	float bars = step(0.46, fract((wp.x - center.x) * 9.5));
	float cross_bar = 1.0 - step(0.045, abs(wp.y - center.y));
	slot_mask = max(slot_mask, inner * (1.0 - max(bars, cross_bar)));
	rim_mask = max(rim_mask, clamp(outer - inner * 0.65, 0.0, 1.0));
}

void fragment() {
	vec2 wp = (UV - vec2(0.5)) * world_size;

	// Shared 3-noise evaluation reused across anti-tiling, zones, decals, moss & puddles
	float macro_n = value_noise(wp * 0.045);
	float detail_n = value_noise(wp * 0.34);
	float mid_n = value_noise(wp * 0.11 + vec2(3.7, -5.1));
	float anti_blend = smoothstep(0.32, 0.68, macro_n * 0.72 + mid_n * 0.28);
	float zone_warp = ((macro_n * 0.68 + mid_n * 0.32) - 0.5) * 14.0;

	// =========================================================================
	// 1. FOUR ORGANIC SURFACE ZONES (tight transition bands -> single-zone fast path)
	// =========================================================================
	float factory_apron = rect_mask(wp + vec2(zone_warp * 0.25, zone_warp * 0.20), vec2(-12.0, -45.0), vec2(44.0, 31.0), 5.5);
	float dock_apron = 1.0 - smoothstep(10.0, 15.0, length(wp - vec2(-46.0, -10.0)) + zone_warp * 0.30);
	float overpass_apron = 1.0 - smoothstep(12.0, 17.5, length(wp - vec2(75.0, 48.0)) + zone_warp * 0.30);
	float silo_apron = 1.0 - smoothstep(10.0, 14.5, length(wp - vec2(44.0, -32.0)) + zone_warp * 0.25);
	float tower_apron = 1.0 - smoothstep(6.5, 10.5, length(wp - vec2(-64.0, -18.0)) + zone_warp * 0.22);
	float runway_cutout = rect_mask(wp, vec2(0.0, 4.0), vec2(10.5, 25.0), 4.0);
	float concrete_mask = clamp(max(max(factory_apron, dock_apron), max(max(overpass_apron, silo_apron), tower_apron)) * (1.0 - runway_cutout * 0.90), 0.0, 1.0);

	float west_rally = smoothstep(-40.0, -48.0, wp.x + zone_warp * 0.48) * smoothstep(-6.0, 4.0, wp.y + zone_warp * 0.40);
	float east_rally = smoothstep(64.0, 74.0, wp.x + zone_warp * 0.48) * (1.0 - smoothstep(24.0, 34.0, wp.y + zone_warp * 0.32));
	float radial_dist = length(wp * vec2(0.92, 0.98)) + zone_warp * 0.72;
	float outer_gravel_ring = smoothstep(66.0, 78.0, radial_dist);
	float gravel_mask = clamp(max(max(west_rally, east_rally), outer_gravel_ring) * (1.0 - overpass_apron * 0.88) * (1.0 - tower_apron * 0.80), 0.0, 1.0);

	float outskirt_blend = smoothstep(92.0, 110.0, radial_dist + (detail_n - 0.5) * 1.8);

	float w_gravel = gravel_mask;
	float w_concrete = concrete_mask * (1.0 - w_gravel);
	float w_asphalt = clamp(1.0 - w_gravel - w_concrete, 0.0, 1.0);

	// Fast dominant-zone full PBR + cheap 1-tap albedo blend ONLY on narrow transition edges
	vec3 col_acc;
	vec3 nrm_acc;
	float rgh_acc;

	if (w_gravel >= w_asphalt && w_gravel >= w_concrete) {
		sample_zone_primary(gravel_rally_albedo, gravel_rally_normal, gravel_rally_roughness, wp, gravel_tile_size, anti_blend, col_acc, nrm_acc, rgh_acc);
		col_acc *= gravel_rally_tint.rgb;
		rgh_acc = clamp(rgh_acc * 0.95 + 0.08, 0.62, 0.97);
		if (w_asphalt > 0.05) {
			vec3 sec_col = texture(asphalt_albedo, wp / tile_size).rgb * asphalt_tint.rgb;
			col_acc = mix(col_acc, sec_col, w_asphalt);
			rgh_acc = mix(rgh_acc, 0.62, w_asphalt * 0.6);
		} else if (w_concrete > 0.05) {
			vec3 sec_col = texture(patched_concrete_albedo, wp / concrete_tile_size).rgb * concrete_apron_tint.rgb;
			col_acc = mix(col_acc, sec_col, w_concrete);
		}
	} else if (w_concrete >= w_asphalt) {
		sample_zone_primary(patched_concrete_albedo, patched_concrete_normal, patched_concrete_roughness, wp, concrete_tile_size, anti_blend, col_acc, nrm_acc, rgh_acc);
		col_acc *= concrete_apron_tint.rgb;
		rgh_acc = clamp(rgh_acc * 0.94 + 0.06, 0.45, 0.95);
		if (w_asphalt > 0.05) {
			vec3 sec_col = texture(asphalt_albedo, wp / tile_size).rgb * asphalt_tint.rgb;
			col_acc = mix(col_acc, sec_col, w_asphalt);
		} else if (w_gravel > 0.05) {
			vec3 sec_col = texture(gravel_rally_albedo, wp / gravel_tile_size).rgb * gravel_rally_tint.rgb;
			col_acc = mix(col_acc, sec_col, w_gravel);
			rgh_acc = mix(rgh_acc, 0.88, w_gravel);
		}
	} else {
		sample_zone_primary(asphalt_albedo, asphalt_normal, asphalt_roughness, wp, tile_size, anti_blend, col_acc, nrm_acc, rgh_acc);
		col_acc *= asphalt_tint.rgb;
		rgh_acc = clamp(rgh_acc * 0.90 + 0.14, 0.36, 0.92);
		if (w_concrete > 0.05) {
			vec3 sec_col = texture(patched_concrete_albedo, wp / concrete_tile_size).rgb * concrete_apron_tint.rgb;
			col_acc = mix(col_acc, sec_col, w_concrete);
		} else if (w_gravel > 0.05) {
			vec3 sec_col = texture(gravel_rally_albedo, wp / gravel_tile_size).rgb * gravel_rally_tint.rgb;
			col_acc = mix(col_acc, sec_col, w_gravel);
			rgh_acc = mix(rgh_acc, 0.88, w_gravel);
		}
	}

	float paved_mask = clamp(1.0 - w_gravel, 0.0, 1.0);
	float concrete_slab_zone = smoothstep(0.35, 0.72, w_concrete);

	// Macro tonal breakup everywhere; concrete expansion seams ONLY on concrete apron zones (never bright crosses on dark asphalt)
	vec3 yard_col = col_acc * (0.88 + 0.20 * macro_n);
	float yard_rgh = rgh_acc;
	vec3 yard_nrm = nrm_acc;

	if (concrete_slab_zone > 0.02) {
		vec2 slab_id = floor(wp / slab_size);
		float slab_tone = hash21(slab_id);
		vec2 slab_uv = abs(fract(wp / slab_size + 0.5) - 0.5) * slab_size;
		float edge_dist = min(slab_uv.x, slab_uv.y);
		float joint_mask = (1.0 - smoothstep(0.028, 0.068, edge_dist)) * concrete_slab_zone;
		yard_col *= (1.0 + 0.06 * slab_tone * concrete_slab_zone);
		yard_col = mix(yard_col, joint_color.rgb, joint_mask * 0.65);

		// Subtle dark olive moss along weathered outer concrete seams only
		float moss_n = mid_n * 0.65 + detail_n * 0.35;
		float seam_moss = (1.0 - smoothstep(0.03, 0.18, edge_dist)) * concrete_slab_zone * smoothstep(0.54, 0.78, moss_n);
		yard_col = mix(yard_col, vec3(0.09, 0.12, 0.055), seam_moss * 0.36);
		yard_rgh = mix(yard_rgh, 0.94, seam_moss * 0.35);
	}

	// Subtle moss/weed rim right at the gravel-to-pavement border
	float border_moss = smoothstep(0.15, 0.60, w_gravel) * smoothstep(0.15, 0.60, paved_mask) * smoothstep(0.48, 0.74, mid_n * 0.6 + detail_n * 0.4);
	yard_col = mix(yard_col, vec3(0.11, 0.14, 0.065), border_moss * 0.45);

	// =========================================================================
	// 2. PROCEDURAL GROUND DECALS & INDUSTRIAL MARKINGS (ZERO EXTRA DRAW CALLS)
	// =========================================================================
	float paint_wear = smoothstep(0.24, 0.78, detail_n * 0.72 + macro_n * 0.28);

	// 2a. Launchpad -> Mega-Factory Runway Lines & Directional Chevrons
	float lane_x = abs(abs(wp.x) - 6.0);
	float in_straight = step(-24.0, wp.y) * step(wp.y, 26.0);
	float lane_line = (1.0 - smoothstep(0.07, 0.13, lane_x)) * in_straight * step(0.32, fract(wp.y * 0.25)) * 0.58 * paint_wear;

	float chev_in = step(-20.0, wp.y) * step(wp.y, 11.0) * step(abs(wp.x), 3.6);
	float chev_cell = fract((wp.y - abs(wp.x) * 0.65) * 0.16);
	float chev_stripe = (smoothstep(0.10, 0.14, chev_cell) - smoothstep(0.20, 0.24, chev_cell)) * chev_in * 0.44 * paint_wear;

	// 2b. Striped Hazard Crosswalk directly outside Mega-Factory Main Drive-In Bay
	float xwalk_box = rect_mask(wp, vec2(0.0, -25.1), vec2(8.5, 1.05), 0.08);
	float xwalk_diag = step(0.46, fract((wp.x + wp.y * 0.85) * 0.62));
	float xwalk_border = clamp(rect_mask(wp, vec2(0.0, -25.1), vec2(8.6, 1.18), 0.06) - xwalk_box, 0.0, 1.0);
	float xwalk_yellow = clamp((xwalk_box * xwalk_diag + xwalk_border * 0.75) * 0.72 * paint_wear, 0.0, 0.75);
	float xwalk_dark = xwalk_box * (1.0 - xwalk_diag) * 0.52 * paint_wear;

	// 2c. Bold Worn 'H' Helipad Circle on Open West-Central Pad at (-14, 14)
	float hp_paint = 0.0;
	vec2 hp = wp - vec2(-14.0, 14.0);
	if (abs(hp.x) < 4.7 && abs(hp.y) < 4.7) {
		float hp_r = length(hp);
		float hp_ring = (1.0 - smoothstep(0.18, 0.28, abs(hp_r - 4.2))) * 0.74;
		float hp_inner_ring = (1.0 - smoothstep(0.06, 0.12, abs(hp_r - 3.65))) * 0.45;
		float h_left = rect_mask(hp, vec2(-1.15, 0.0), vec2(0.26, 1.85), 0.05);
		float h_right = rect_mask(hp, vec2(1.15, 0.0), vec2(0.26, 1.85), 0.05);
		float h_bar = rect_mask(hp, vec2(0.0, 0.0), vec2(1.15, 0.26), 0.05);
		float hp_letter = clamp(max(max(h_left, h_right), h_bar), 0.0, 1.0) * 0.78;
		hp_paint = clamp(max(max(hp_ring, hp_inner_ring), hp_letter) * paint_wear * paved_mask, 0.0, 0.78);
	}

	yard_col = mix(yard_col, vec3(0.09, 0.095, 0.105), xwalk_dark);
	float amber_mark = clamp(lane_line + xwalk_yellow, 0.0, 0.76) * paved_mask;
	yard_col = mix(yard_col, vec3(0.82, 0.67, 0.28), amber_mark);
	float white_mark = clamp(chev_stripe + hp_paint, 0.0, 0.78) * paved_mask;
	yard_col = mix(yard_col, vec3(0.80, 0.81, 0.78), white_mark);

	// 2d. Branch-Guarded Tire Skid Arcs & Drift Marks
	float skid_sweeper = skid_arc_mask(wp, vec2(16.0, 22.0), 26.5, 0.15, 1.75, detail_n) * paved_mask;
	float skid_rally = skid_arc_mask(wp, vec2(-60.0, 24.0), 17.5, -0.85, 0.75, detail_n);
	float skid_truck = skid_arc_mask(wp, vec2(-38.0, -2.0), 8.2, -2.55, -0.65, detail_n) * paved_mask;
	float skid_mask = clamp(max(max(skid_sweeper, skid_rally * 0.85), skid_truck * 0.75) * 0.58, 0.0, 0.62);
	yard_col = mix(yard_col, yard_col * 0.34 + vec3(0.015, 0.015, 0.018), skid_mask);
	yard_rgh = mix(yard_rgh, 0.86, skid_mask * 0.5);

	// 2e. Recessed Storm-Drain Grates along Mega-Factory Concrete Apron & Loading Dock
	float g_slot = 0.0;
	float g_rim = 0.0;
	drain_grate_mask(wp, vec2(-10.5, -21.0), g_slot, g_rim);
	drain_grate_mask(wp, vec2(10.5, -21.0), g_slot, g_rim);
	drain_grate_mask(wp, vec2(-28.0, -20.5), g_slot, g_rim);
	drain_grate_mask(wp, vec2(-41.5, -10.0), g_slot, g_rim);
	yard_col = mix(yard_col, vec3(0.18, 0.19, 0.20), g_rim * 0.82);
	yard_col = mix(yard_col, vec3(0.025, 0.028, 0.032), g_slot * 0.94);
	yard_rgh = mix(yard_rgh, 0.44, g_rim * 0.70);

	// 2f. Dark Glossy Oil Spills near Abandoned Cargo Truck (-34, -6) & Loading Dock (-43, -10)
	float oil_mask = 0.0;
	if (wp.x < -29.0 && wp.x > -47.0 && wp.y < -1.5 && wp.y > -15.5) {
		float oil_warp = (detail_n - 0.5) * 1.1;
		float oil1 = 1.0 - smoothstep(0.95, 2.05, length((wp - vec2(-33.4, -5.4)) * vec2(1.0, 1.35)) + oil_warp);
		float oil2 = 1.0 - smoothstep(0.75, 1.70, length((wp - vec2(-35.8, -8.2)) * vec2(1.3, 0.95)) - oil_warp * 0.8);
		float oil3 = 1.0 - smoothstep(0.90, 1.95, length((wp - vec2(-42.8, -11.2)) * vec2(1.1, 1.25)) + oil_warp * 0.9);
		oil_mask = clamp(max(max(oil1, oil2), oil3) * paved_mask, 0.0, 1.0);
		if (oil_mask > 0.01) {
			float irid_phase = dot(wp, vec2(2.6, 3.1)) + detail_n * 5.0;
			vec3 oil_irid = vec3(0.035, 0.045, 0.065) + 0.022 * vec3(sin(irid_phase), sin(irid_phase + 2.1), sin(irid_phase + 4.2));
			yard_col = mix(yard_col, yard_col * 0.18 + oil_irid, oil_mask * 0.88);
		}
	}

	// =========================================================================
	// 3. OUTER DIRT OUTSKIRTS & DYNAMIC RAINWATER PUDDLE REFLECTIONS
	// =========================================================================
	vec3 base_col = yard_col;
	vec3 base_nrm = yard_nrm;
	float base_rgh = yard_rgh;

	if (outskirt_blend > 0.01) {
		vec2 outskirt_uv = wp / outskirt_tile_size;
		vec3 o_col = texture(outskirt_albedo, outskirt_uv).rgb * outskirt_tint.rgb * (0.86 + 0.24 * macro_n);
		base_col = mix(base_col, o_col, outskirt_blend);
		base_rgh = mix(base_rgh, 0.90, outskirt_blend);
	}

	// Dynamic rainwater puddle reflection zones (reuses macro_n + mid_n + detail_n -> 0 extra noise calls!)
	float puddle_field = macro_n * 0.48 + mid_n * 0.34 + detail_n * 0.18;
	float puddle_threshold = mix(1.05, 0.45, clamp(puddle_wetness, 0.0, 1.0));
	float raw_puddle = smoothstep(puddle_threshold, puddle_threshold + 0.14, puddle_field);
	float damp_halo = smoothstep(puddle_threshold - 0.14, puddle_threshold + 0.04, puddle_field);
	float pad_keepout = smoothstep(2.4, 4.6, length(wp - vec2(0.0, 20.0)));
	float yard_water_zone = (1.0 - outskirt_blend) * (1.0 - w_gravel * 0.72) * pad_keepout;
	float puddle_mask = clamp(raw_puddle * yard_water_zone * smoothstep(0.02, 0.18, puddle_wetness), 0.0, 1.0);
	float damp_mask = clamp(damp_halo * yard_water_zone * smoothstep(0.02, 0.25, puddle_wetness), 0.0, 1.0);

	vec3 wet_col = base_col * mix(1.0, 0.48, damp_mask * 0.82);
	wet_col = mix(wet_col, wet_col * 0.72 + vec3(0.015, 0.020, 0.028), puddle_mask * 0.55);

	float glossy_mask = max(puddle_mask, oil_mask * 0.90);
	vec3 final_nrm = mix(base_nrm, vec3(0.5, 0.5, 1.0), glossy_mask * 0.94);
	float damp_rgh = mix(base_rgh, min(base_rgh, 0.30), damp_mask * 0.75);
	float final_rgh = mix(damp_rgh, 0.035, puddle_mask);
	final_rgh = mix(final_rgh, 0.065, oil_mask);
	float final_spec = mix(0.46, 0.86, clamp(damp_mask * 0.4 + glossy_mask * 0.85, 0.0, 1.0));

	ALBEDO = wet_col;
	NORMAL_MAP = final_nrm;
	NORMAL_MAP_DEPTH = mix(normal_depth, 0.08, glossy_mask);
	ROUGHNESS = clamp(final_rgh, 0.025, 0.98);
	SPECULAR = final_spec;
	METALLIC = clamp(g_rim * 0.55 + oil_mask * 0.12, 0.0, 0.65);
}
