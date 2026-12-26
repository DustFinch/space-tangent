// SPDX-License-Identifier: GPL-2.0-or-later
shader_type spatial;
render_mode unshaded;

#include "res://Shaders/earth_atmosphere.gdshaderinc"
#include "res://Shaders/earth_orbit_geometry.gdshaderinc"
#include "res://Shaders/atmosphere_lookup.gdshaderinc"

uniform sampler2D day_map : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D cloud_map : filter_linear_mipmap, repeat_enable;
uniform bool has_cloud_map = false;
uniform bool show_atmosphere = true;
uniform mat3 world_to_earth = mat3(1.0);
uniform float lunar_strength;
uniform vec3 moon_direction;
varying vec3 model_surface;
varying flat vec3 model_eye;

void vertex() {
    model_surface = VERTEX;
    model_eye = (inverse(MODEL_MATRIX) * vec4(CAMERA_POSITION_WORLD, 1.0)).xyz;
}

#include "res://Shaders/earth_weather.gdshaderinc"

// Estimate the ocean mask from the unlit map. Reject nearly neutral ice,
// arid land and cloud whites. Use a finite roughness lobe for sun and moon.
float sea_glint(vec3 n, vec3 view, vec3 light) {
    float incidence = max(0.0, dot(n, light));
    vec3 h = light + view;
    float cos_h = max(0.0, dot(n, h) * inversesqrt(max(1e-6, dot(h, h))));
    float fresnel = 0.08 + 0.92 * pow(1.0 - clamp(dot(view, n), 0.0, 1.0), 5.0);
    return smoothstep(0.0, 0.12, incidence) * fresnel *
        (4.8 * pow(cos_h, 640.0) + 0.75 * pow(cos_h, 125.0));
}

void fragment() {
    vec3 eye = model_eye * earth_radius_km;
    vec3 ray = normalize(model_surface - model_eye);
    // The inscribed triangles can sit kilometres below the optical surface.
    // End the air column at the spherical intersection, especially at grazing angles.
    float entry = earth_intersections(eye, ray, earth_radius_km).x;
    vec3 surface = entry > 0.0 && length(model_eye) < 128.0
        ? eye + ray * entry : normalize(model_surface) * earth_radius_km;
    vec3 normal = normalize(surface);
    vec2 coordinates = globe_uv(normal);
    float direct = max(0.0, dot(normal, sun_direction)) * earth_solar_visibility(surface);
    float reflected = max(0.0, dot(normal, moon_direction)) * lunar_strength;
    vec2 dx = globe_gradient(dFdx(coordinates), coordinates.y);
    vec2 dy = globe_gradient(dFdy(coordinates), coordinates.y);
    vec3 color = textureGrad(day_map, coordinates, dx, dy).rgb;
    if (OUTPUT_IS_SRGB) {
        color = air_srgb_to_linear(color);
    }
    float water = smoothstep(0.04, 0.42, (color.b - max(color.r, color.g)) / max(0.033, color.b));
    float shadow = 1.0;
    if (has_cloud_map && direct > 0.0) {
        vec3 caster = normalize(surface + sun_direction * (6.0 / max(0.09, dot(normal, sun_direction))));
        float cloud_depth = textureGrad(cloud_map, globe_uv(caster), dx, dy).r;
        shadow -= 0.62 * smoothstep(0.07, 0.92, cloud_depth);
    }
    color *= 0.012 + 0.98 * direct * shadow + 0.075 * reflected;
    color += water * (vec3(1.0, 0.87, 0.65) * sea_glint(normal, -ray, sun_direction)
                      * shadow * earth_solar_visibility(surface)
                    + vec3(0.42, 0.63, 1.0) * sea_glint(normal, -ray, moon_direction) * lunar_strength);
    if (has_night_map) {
        float city = textureGrad(night_map, coordinates, dx, dy).r;
        city = OUTPUT_IS_SRGB ? air_srgb_to_linear(vec3(city)).r : city;
        color += vec3(1.0, 0.69, 0.35) * (1.1 * city * (1.0 - smoothstep(0.0, 0.16, dot(normal, sun_direction))));
    }

    float end = max(0.0, dot(surface - eye, ray));
    vec2 column = vec2(0.0);
    vec3 radiance = vec3(0.0);
    vec2 air_path = earth_intersections(eye, ray, earth_radius_km + AIR_TOP_KM);
    float start = max(0.0, air_path.x);
    if (has_cloud_map) {
        float top = max(0.0, earth_intersections(eye, ray, earth_radius_km + 10.0).x);
        float base = min(end, max(0.0, earth_intersections(eye, ray, earth_radius_km + 2.0).x));
        vec3 middle = eye + ray * (0.5 * (top + base));
        float footprint = max(length(dFdx(middle)), length(dFdy(middle)));
        vec3 axis = normalize(middle);
        float daylight = max(0.0, dot(axis, sun_direction)) * earth_solar_visibility(middle);
        float moonlight = max(0.0, dot(axis, moon_direction)) * lunar_strength;
        vec3 light = vec3(0.014 + 0.88 * daylight)
            + vec3(0.31, 0.39, 0.54) * moonlight
            + vec3(0.30, 0.13, 0.045) * city_uplight(axis, dot(axis, sun_direction));
        vec2 uv = globe_uv(axis);
        vec2 cloud_dx = globe_gradient(dFdx(uv), uv.y);
        vec2 cloud_dy = globe_gradient(dFdy(uv), uv.y);
        if (base > top) {
            vec4 volume = vec4(0.0);
            for (int i = 0; i < 4; ++i) {
                float t = (float(i) + 0.5) * 0.25;
                vec3 point = eye + ray * mix(top, base, t);
                float regional = textureGrad(cloud_map, globe_uv(normalize(point)), cloud_dx, cloud_dy).r;
                float density = cloud_density(point, regional, footprint);
                float depth = density * (0.72 + 0.28 * density) * min(1.0, 0.063 * (base - top));
                float amount = (1.0 - volume.a) * (1.0 - exp(-depth));
                volume += amount * vec4(light * (1.12 - 0.50 * t), 1.0);
            }
            color = color * (1.0 - volume.a) + volume.rgb;
        }
    }
    if (show_atmosphere && use_atmosphere_lookup) {
        vec3 transmission;
        vec3 entry;
        sample_atmosphere_lookup(eye, ray, sun_direction, earth_radius_km, transmission, radiance, entry);
        float air_start = max(0.0, dot(entry - eye, ray));
        color = color * transmission + radiance * earth_air_visibility(eye, ray, air_start, end, earth_radius_km);
    } else if (show_atmosphere && end > start) {
        air_integrate(eye, ray, sun_direction, earth_radius_km, start, end, 24, column, radiance);
        color = color * exp(-air_extinction(column)) + (1.0 - exp(-2.3 * radiance));
    }
    if (show_atmosphere) {
        vec2 oval = earth_intersections(eye, ray, earth_radius_km + 96.0);
        if (oval.x > 0.0 && oval.x < end) {
            color += polar_curtain(eye + ray * oval.x, sun_direction);
        }
    }
    ALBEDO = OUTPUT_IS_SRGB ? air_linear_to_srgb(color) : color;
}
