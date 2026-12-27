// SPDX-License-Identifier: GPL-2.0-or-later
shader_type spatial;
render_mode unshaded;

uniform sampler2D surface_map : source_color, filter_linear_mipmap, repeat_enable;
#include "res://Shaders/ring_shadow.gdshaderinc"
#include "res://Shaders/planet_activity.gdshaderinc"
uniform vec4 surface_color : source_color = vec4(1.0);
uniform bool has_surface_map;
uniform float prime_meridian_offset;
uniform float polar_ratio = 0.902;
varying vec3 globe_direction;

void vertex() {
    globe_direction = normalize(VERTEX);
}

void fragment() {
    vec3 unit = normalize(globe_direction);
    vec3 point = unit * vec3(1.0, polar_ratio, 1.0);
    vec3 normal = normalize(unit / vec3(1.0, polar_ratio, 1.0));
    float incidence = max(dot(normal, sun_in_body), 0.0);
    float visibility = 1.0;
    if (cast_ring_shadows && abs(sun_in_body.y) > 0.00001) {
        // Sample the projected ring map before clipping its edges. A hard
        // discard aliases against the moving cloud tops at grazing incidence.
        float along = -point.y / sun_in_body.y;
        float radius = length(point.xz + sun_in_body.xz * along);
        float u = (radius - ring_inner) / (ring_outer - ring_inner);
        float half_pixel = max(0.00001, 0.5 * fwidth(u));
        float coverage = clamp((min(u + half_pixel, 1.0) - max(u - half_pixel, 0.0)) / (2.0 * half_pixel), 0.0, 1.0);
        float opacity = texture(rings_map, vec2(u, 0.5)).a;
        if (along > 0.0) visibility -= 0.9 * opacity * coverage;
    }
    vec3 color = has_surface_map ? texture(surface_map, UV + vec2(prime_meridian_offset, 0.0)).rgb : surface_color.rgb;
    vec3 thermal;
    color = weather_color(color, unit, has_surface_map, thermal);
    float intensity = 0.035 + 0.965 * incidence * visibility;
    ALBEDO = color * (OUTPUT_IS_SRGB ? pow(intensity, 1.0 / 2.2) : intensity);
}
