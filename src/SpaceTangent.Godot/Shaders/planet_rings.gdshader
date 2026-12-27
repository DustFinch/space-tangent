// SPDX-License-Identifier: GPL-2.0-or-later
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never;

#include "res://Shaders/archived_occultation.gdshaderinc"

uniform sampler2D rings_map : source_color, filter_linear_mipmap, repeat_disable;
uniform vec3 sun_in_body;
uniform float polar_ratio = 0.902;
uniform float solar_radius_radians;
uniform float close_detail = 0.0;
uniform float orbit_phase;
varying vec3 ring_position;

float fleck(vec2 cell) {
    vec3 p = fract(cell.xyx * vec3(.1031, .1030, .0973));
    p += dot(p, p.yzx + 33.33);
    return fract((p.x + p.y) * p.z);
}

// Vary centre and radius inside each cell and integrate the edge over a
// pixel. These are concentrations of material, not individual chunks of ice.
float aggregate(vec2 p, float width, vec2 sun) {
    vec2 cell = floor(p);
    vec2 jitter = vec2(fleck(cell), fleck(cell + 17.7)) - 0.5;
    float radius = 0.09 + 0.21 * fleck(cell - 4.3);
    vec2 local = fract(p) - 0.5 - jitter * 0.39;
    float edge = min(0.13, 0.55 * width);
    float disc = 1.0 - smoothstep(radius - edge, radius + edge, length(local));
    return disc * (0.25 + 0.83 * dot(local, sun) / radius) * (1.0 - smoothstep(.16, .44, width));
}

void vertex() {
    ring_position = VERTEX;
}

void fragment() {
    vec4 ring = texture(rings_map, UV);
    if (close_detail > 0.0) {
        float r = length(ring_position.xz);
        float footprint = max(fwidth(r), 0.000001);
        float thread = sin(1532.0*r + 2.6*sin(193.0*r)) * (1.0 - smoothstep(.0007,.0025,footprint));
        float braid = sin(437.0*r) * sin(168.0*r) * (1.0 - smoothstep(.003,.009,footprint));
        // Resolve illustrative aggregates only when they span several pixels.
        float angle = orbit_phase;
        mat2 spin = mat2(vec2(cos(angle),sin(angle)),vec2(-sin(angle),cos(angle)));
        vec2 p = spin * ring_position.xz;
        vec2 light = spin * sun_in_body.xz;
        float cell = max(length(dFdx(p)), length(dFdy(p)));
        float grain = 0.0;
        if (cell < 0.00072) {
            grain = aggregate(p * 620.0, cell * 620.0, light)
                + aggregate(p * 1337.0 + 5.3, cell * 1337.0, light)
                + aggregate(p * 3100.0, cell * 3100.0, light);
        }
        float factor = close_detail * (.11 * thread + .12 * braid + .42 * grain);
        ring.rgb *= 1.0 + factor;
        ring.a = clamp(ring.a * (1.0 + .6 * factor), 0.0, 1.0);
    }
    vec3 point = ring_position / vec3(1.0, polar_ratio, 1.0);
    vec3 ray = normalize(sun_in_body / vec3(1.0, polar_ratio, 1.0));
    float distance = -dot(point, ray);
    float visibility = 1.0;
    // The projected penumbra may be much narrower than a pixel.
    float miss = length(point + ray * distance);
    float footprint = max(0.00005, 0.65 * fwidth(miss));
    if (distance > 0.0) {
        float penumbra = max(distance * solar_radius_radians / polar_ratio, footprint);
        visibility = smoothstep(1.0 - penumbra, 1.0 + penumbra, miss);
    }
    visibility *= archived_light_visibility(ring_position, sun_in_body, archived_light_angle, true);
    float intensity = 0.035 + 0.965 * visibility;
    ALBEDO = ring.rgb * (OUTPUT_IS_SRGB ? pow(intensity, 1.0 / 2.2) : intensity);
    ALPHA = ring.a;
}
