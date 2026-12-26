// SPDX-License-Identifier: GPL-2.0-or-later
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, blend_add;

uniform bool icy;
uniform float phase;
uniform float detail;
uniform vec3 light_in_body;
uniform mat3 body_from_world;
varying float illumination;
varying vec3 plume;

void vertex() {
    float h = VERTEX.y + 0.5;
    vec2 radial = VERTEX.xz;
    float spread = icy ? 0.018 + 0.19 * h : 0.043 + 1.11 * h * h;
    float altitude = icy ? h : 3.5 * h * (1.0 - h);
    VERTEX = vec3(radial.x * spread, altitude, radial.y * spread);
    plume = vec3(radial, h);
    vec3 axis = normalize(body_from_world * MODEL_MATRIX[1].xyz);
    illumination = 0.16 + 0.84 * smoothstep(-0.15, 0.28, dot(axis, light_in_body));
}

void fragment() {
    float h = plume.z;
    float density = 1.0 - smoothstep(icy ? 0.0 : 0.29, 1.0, h);
    density *= 0.06 + 0.94 * pow(abs(dot(normalize(NORMAL), VIEW)), 1.45);
    float wisp = 0.62 + 0.22 * sin(7.0 * plume.x + 8.0 * h - 2.0 * phase) +
        0.16 * sin(12.0 * plume.y + 13.0 * h - phase);
    float pulse = 0.78 + 0.22 * sin(17.0 * h - 3.0 * phase);
    vec3 gas = icy ? vec3(0.65, 0.82, 1.0) : mix(vec3(1.0,0.27,0.04), vec3(.59,.72,1.0), smoothstep(.02,.31,h));
    ALBEDO = gas * max(illumination, icy ? 0.73 : 0.82 - 1.1 * h);
    ALPHA = detail * pulse * wisp * density * (icy ? 0.87 : 0.67);
}
