// SPDX-License-Identifier: GPL-2.0-or-later
shader_type spatial;
render_mode unshaded;

#include "res://Shaders/earth_atmosphere.gdshaderinc"
#include "res://Shaders/earth_orbit_geometry.gdshaderinc"
#include "res://Shaders/atmosphere_lookup.gdshaderinc"

uniform sampler2D day_map : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D night_map : source_color, filter_linear_mipmap, repeat_enable;
uniform sampler2D cloud_map : filter_linear_mipmap, repeat_enable;
uniform bool has_night_map = false;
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

void fragment() {
    vec3 eye = model_eye * earth_radius_km;
    vec3 surface = normalize(model_surface) * earth_radius_km;
    vec3 ray = normalize(model_surface - model_eye);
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
    color *= 0.012 + 0.98 * direct + 0.075 * reflected;
    if (has_night_map) {
        float city = textureGrad(night_map, coordinates, dx, dy).r;
        city = OUTPUT_IS_SRGB ? air_srgb_to_linear(vec3(city)).r : city;
        color += vec3(1.0, 0.69, 0.35) * (1.1 * city * (1.0 - smoothstep(0.0, 0.16, direct)));
    }

    float end = max(0.0, dot(surface - eye, ray));
    vec2 column = vec2(0.0);
    vec3 radiance = vec3(0.0);
    vec2 air_path = earth_intersections(eye, ray, earth_radius_km + AIR_TOP_KM);
    float start = max(0.0, air_path.x);
    if (has_cloud_map) {
        vec2 cloud_path = earth_intersections(eye, ray, earth_radius_km + 8.0);
        float cloud_distance = cloud_path.x;
        vec3 cloud = normalize(eye + ray * cloud_distance);
        vec2 uv = globe_uv(cloud);
        vec2 cloud_dx = globe_gradient(dFdx(uv), uv.y);
        vec2 cloud_dy = globe_gradient(dFdy(uv), uv.y);
        if (cloud_distance >= 0.0 && cloud_distance < end) {
            float coverage = textureGrad(cloud_map, uv, cloud_dx, cloud_dy).r;
            float daylight = max(0.0, dot(cloud, sun_direction)) * earth_solar_visibility(cloud * (earth_radius_km + 8.0));
            float moonlight = max(0.0, dot(cloud, moon_direction)) * lunar_strength;
            float brightness = 0.016 + 0.82 * daylight + 0.37 * moonlight;
            color = mix(color, vec3(brightness), smoothstep(0.06, 0.93, coverage) * 0.88);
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
    ALBEDO = OUTPUT_IS_SRGB ? air_linear_to_srgb(color) : color;
}
