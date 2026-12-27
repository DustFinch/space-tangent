// SPDX-License-Identifier: GPL-2.0-or-later
uniform int activity_body = 0;
uniform float activity_detail;
uniform float activity_phase;
uniform bool activity_clouds;
uniform vec3 vent_axes[5];

float weather_hash(vec2 p) {
    vec3 q = fract(p.xyx * vec3(0.1031, 0.1030, 0.0973));
    q += dot(q, q.yzx + 33.33);
    return fract((q.x + q.y) * q.z);
}

float weather_noise(vec2 p) {
    vec2 i = floor(p);
    vec2 t = smoothstep(vec2(0.0), vec2(1.0), fract(p));
    return mix(mix(weather_hash(i), weather_hash(i + vec2(1,0)), t.x),
        mix(weather_hash(i + vec2(0,1)), weather_hash(i + 1.0), t.x), t.y);
}

#include "res://Shaders/weather_noise.gdshaderinc"

// Rotate successive octaves to avoid an axis-aligned lattice at the poles.
float mantle(vec3 p) {
    vec3 q = mat3(vec3(0.0,0.8,0.6), vec3(-0.8,0.36,-0.48), vec3(-0.6,-0.48,0.64)) * p;
    return 0.62 * cloud_noise(q) + 0.26 * cloud_noise(p * 2.15 + 8.0) + 0.12 * cloud_noise(q * 4.7);
}

vec3 weather_color(vec3 base, vec3 n, bool mapped, out vec3 thermal) {
    thermal = vec3(0.0);
    if (activity_body == 0 || activity_detail <= 0.0) { return base; }
    float footprint = max(length(dFdx(n)), length(dFdy(n)));
    vec3 original = base;
    float t = activity_phase;
    if (activity_body == 501 || activity_body == 602) {
        bool ice = activity_body == 602;
        if (!mapped) {
            float fields = mantle(n * 7.0);
            float folds = mantle(n * 26.0 + fields * 3.2);
            float grit = (cloud_noise(n * 109.0 + folds) - 0.5) * (1.0 - smoothstep(.004,.012,footprint));
            float vein = abs(sin(53.0 * n.x + 17.0 * n.z + 24.0 * fields + 3.0 * folds));
            if (ice) {
                float grooves = (1.0 - smoothstep(0.0, 0.22, vein)) * smoothstep(0.25, 0.96, abs(n.y));
                base = mix(vec3(0.32,0.51,0.65), vec3(0.95,0.99,1.0),
                    clamp(0.49 * fields + 1.1 * folds - 0.42 * grooves + 0.21 * grit, 0.0, 1.0));
            } else {
                base = mix(vec3(0.29,0.072,0.014), vec3(0.99,0.76,0.23), smoothstep(0.24,0.54,fields));
                base = mix(base, vec3(0.83,0.76,0.54), smoothstep(0.46,0.76,folds));
                base *= 0.80 + 0.34 * folds + 0.32 * grit;
            }
        }
        for (int i = 0; i < 5; i++) {
            if (!ice && i == 4) { break; }
            float d = length(n - vent_axes[i]);
            if (ice) {
                base *= mix(vec3(0.22,0.52,0.67), vec3(1.0), smoothstep(0.0,0.067,d));
            } else {
                float crater = 1.0 - smoothstep(0.02,0.10,d);
                base *= mix(vec3(1.0), vec3(0.22,0.063,0.015), crater);
                float pulse = 0.82 + 0.18 * cos(t * 3.0 + float(i));
                thermal += vec3(3.0,0.39,0.019) * pulse * exp(-d * 106.0) * activity_detail;
            }
        }
    } else if (activity_clouds && activity_body == 499) {
        // A rotating, seasonally varying dust front, with distinct source lobes.
        vec2 drift = vec2(cos(t), sin(t));
        vec3 wind = vec3(dot(drift,n.xz), n.y, dot(vec2(-drift.y,drift.x),n.xz));
        float gust = mantle(wind * vec3(5,11,5) + 1.3 * sin(2.0 * t));
        float fine = mantle(wind * vec3(18,44,18) + 2.5 * gust);
        float front = 0.53 + 0.18 * sin(4.0 * wind.x + 2.0 * t) + 0.20 * wind.z;
        float storm = smoothstep(0.44, 0.77, 0.54*gust + 0.23*fine + 0.42*front - 0.42 * n.y*n.y);
        base = mix(base, vec3(0.96,0.60,0.27) * (0.50 + 0.58 * fine), storm * (0.65 + 0.23 * cos(t)));
    } else if (activity_clouds && activity_body == 699) {
        // The map already carries Saturn's zonal colour. Broad, low-contrast
        // wisps under haze preserve it without overlaying Jupiter's fine jets.
        float lat = n.y;
        float drift = t + 0.42 * sin(15.0 * lat);
        vec2 axis = vec2(cos(drift), sin(drift));
        vec2 wind = vec2(dot(n.xz, axis), dot(n.xz, vec2(-axis.y, axis.x)));
        float haze = weather_noise(wind * 2.8 + lat * 6.0);
        float zone = lat + (haze - 0.5) * 0.014;
        float plume = weather_noise(vec2(wind.x * 4.0 + wind.y, zone * 25.0));
        float resolved = 1.0 - smoothstep(0.008, 0.035, fwidth(zone));
        float contrast = (plume - 0.5) * 0.065 + 0.014 * sin(34.0 * zone + haze);
        base = mix(base, vec3(0.88, 0.80, 0.67), 0.055 + 0.055 * haze);
        base *= 1.0 + contrast * resolved;
    } else if (activity_clouds) {
        // Opposing zonal jets advect cloud detail over the fixed albedo map.
        bool cold = activity_body >= 799;
        float lat = n.y;
        float flow = sin(lat * (cold ? 21.0 : 39.0));
        float drift = t + 0.8 * flow;
        vec2 v = vec2(cos(drift), sin(drift));
        vec2 path = vec2(dot(n.xz, v), dot(n.xz, vec2(-v.y,v.x)));
        float latitude = lat + 0.018 * (weather_noise(path * 4.0 + lat * 14.0) - 0.5);
        float width = fwidth(latitude);
        float belt = sin(latitude * (cold ? 33.0 : 67.0) + 0.72 * sin(latitude * 17.0));
        float streak = weather_noise(vec2(path.x * 6.0 + path.y * 3.0, latitude * 88.0));
        float curl = weather_noise(vec2(path.y * 17.0, latitude * 178.0 + streak * 1.4));
        float wisps = 0.26 * belt * (1.0 - smoothstep(.013, .04, width))
            + 0.84 * (streak - 0.5) * (1.0 - smoothstep(.004,.015,width))
            + 0.47 * (curl - 0.5) * (1.0 - smoothstep(.002,.007,width));
        float strength = activity_body == 799 ? 0.14 : activity_body == 599 ? 0.25 : 0.36;
        base *= max(0.2, 1.0 + strength * wisps);
        base += vec3(0.14,0.16,0.20) * smoothstep(0.59,0.86, wisps) * (cold ? 0.68 : 0.31);
    }
    return mix(original, base, activity_detail);
}
