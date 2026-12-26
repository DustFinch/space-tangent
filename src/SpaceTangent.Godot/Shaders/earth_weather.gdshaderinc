// SPDX-License-Identifier: GPL-2.0-or-later
// Both renderers supply a transform from their own scene axes to terrestrial XYZ.
uniform sampler2D night_map : source_color, filter_linear_mipmap, repeat_enable;
uniform bool has_night_map = false;

vec2 globe_uv(vec3 normal) {
    vec3 terrestrial = world_to_earth * normal;
    float longitude = dot(terrestrial.xy, terrestrial.xy) < 1e-14 ? 0.0 : atan(terrestrial.y, terrestrial.x);
    float latitude = asin(clamp(terrestrial.z, -1.0, 1.0));
    return vec2(0.5 + longitude / TAU, clamp(0.5 - latitude / PI, 0.0001, 0.9999));
}

// Longitude repeats, latitude does not. A quad straddling the date line
// otherwise selects the coarsest mip and draws a dashed meridian.
vec2 globe_gradient(vec2 delta, float v) {
    // Both sampler axes repeat. Near a pole cap the footprint to keep the
    // mip filter from reading the opposite pole across the vertical edge.
    float limit = max(0.00025, 0.45 * min(v, 1.0 - v));
    return clamp(vec2(delta.x - round(delta.x), delta.y), vec2(-limit), vec2(limit));
}

float cloud_hash(vec3 lattice) {
    lattice = fract(lattice * 0.3183099 + vec3(0.13, 0.27, 0.41));
    return fract(17.0 * lattice.x * lattice.y * lattice.z * (lattice.x + lattice.y + lattice.z));
}

float cloud_noise(vec3 position) {
    vec3 corner = floor(position);
    vec3 weight = fract(position);
    weight *= weight * (3.0 - 2.0 * weight);
    float first = mix(
        mix(cloud_hash(corner), cloud_hash(corner + vec3(1.0, 0.0, 0.0)), weight.x),
        mix(cloud_hash(corner + vec3(0.0, 1.0, 0.0)), cloud_hash(corner + vec3(1.0, 1.0, 0.0)), weight.x),
        weight.y);
    float second = mix(
        mix(cloud_hash(corner + vec3(0.0, 0.0, 1.0)), cloud_hash(corner + vec3(1.0, 0.0, 1.0)), weight.x),
        mix(cloud_hash(corner + vec3(0.0, 1.0, 1.0)), cloud_hash(corner + vec3(1.0, 1.0, 1.0)), weight.x),
        weight.y);
    return mix(first, second, weight.z);
}


// Night texture is an emission proxy, blurred over the footprint of a cloud base.
float city_uplight(vec3 normal, float daylight) {
    if (!has_night_map || daylight >= 0.18) { return 0.0; }
    float lights = textureLod(night_map, globe_uv(normal), 2.0).r;
    return (1.0 - smoothstep(0.0, 0.18, daylight)) * smoothstep(0.035, 0.34, lights);
}

// An illustrative pair of folded auroral curtains, fixed in terrestrial space.
// Evaluate at the night-side ray crossing, not on the surface below it.
vec3 polar_curtain(vec3 point, vec3 sun) {
    vec3 n = normalize(point);
    float darkness = 1.0 - smoothstep(-0.26, -0.035, dot(n, sun));
    vec3 local = world_to_earth * n;
    vec3 pole = normalize(vec3(0.055, -0.155, 0.986));
    float latitude = abs(dot(local, pole));
    if (darkness <= 0.0 || latitude < 0.87 || latitude > 0.99) { return vec3(0.0); }
    vec3 plane = local - pole * dot(local, pole);
    float arc = atan(plane.y, plane.x);
    float crest = 0.933 + 0.011 * sin(7.0 * arc) + 0.004 * sin(21.0 * arc + 1.6 * sin(9.0 * arc));
    float distance = abs(latitude - crest);
    float rays = 0.78 + 0.12 * sin(87.0 * arc) + 0.10 * sin(133.0 * arc);
    float folds = 0.5 + 0.28 * cos(4.0 * arc) + 0.22 * sin(13.0 * arc + 3.0 * sin(arc));
    float intensity = darkness * rays * smoothstep(0.12, 0.84, folds);
    float ribbon = exp(-distance * 220.0);
    float echo = exp(-abs(latitude - crest + 0.009 + 0.005 * sin(17.0 * arc)) * 400.0);
    return intensity * (vec3(0.014, 0.29, 0.112) * (ribbon + 0.38 * echo)
                      + vec3(0.046, 0.012, 0.074) * exp(-distance * 82.0));
}

// Short, front-to-back integration in the 2–10 km shell. The regional map
// determines the column density. Only resolve local structure below 4 km/pixel.
float cloud_density(vec3 position, float regional, float footprint) {
    float local_weight = 1.0 - smoothstep(0.35, 4.0, footprint);
    if (local_weight <= 0.0 || regional < 0.01) { return regional; }
    vec3 local = world_to_earth * position;
    float detail = cloud_noise(local / 5.2);
    if (footprint < 1.2) {
        detail += 0.42 * (cloud_noise(local / 1.4) - 0.5) * (1.0 - smoothstep(0.25, 1.2, footprint));
    }
    float shape = smoothstep(0.26, 0.72, detail + (regional - 0.5) * 0.60);
    return mix(regional, clamp(regional * (0.32 + 1.33 * shape), 0.0, 1.0), local_weight);
}
