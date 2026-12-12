// SPDX-License-Identifier: GPL-2.0-or-later
shader_type spatial;
render_mode unshaded;
uniform vec4 photosphere : source_color = vec4(1.0, 0.84, 0.61, 1.0);
varying vec3 surface_direction;

float grain(vec3 p) {
    p = fract(p * 0.1031); p += dot(p, p.yzx + vec3(33.33));
    return fract((p.x + p.y) * p.z);
}
float cloud(vec3 p) {
    vec3 c = floor(p); vec3 f = fract(p); f = f * f * (3.0 - 2.0 * f);
    return mix(mix(mix(grain(c), grain(c + vec3(1,0,0)), f.x), mix(grain(c + vec3(0,1,0)), grain(c + vec3(1,1,0)), f.x), f.y),
        mix(mix(grain(c + vec3(0,0,1)), grain(c + vec3(1,0,1)), f.x), mix(grain(c + vec3(0,1,1)), grain(c + vec3(1,1,1)), f.x), f.y), f.z);
}
void vertex() { surface_direction = normalize(VERTEX); }
void fragment() {
    vec3 p = normalize(surface_direction);
    float toward_eye = max(dot(normalize(NORMAL), VIEW), 0.0);
    float limb = mix(0.45, 1.0, pow(toward_eye, 0.55));
    float fine = (cloud(p * 35.0) - 0.5) * (1.0 - smoothstep(0.15, 0.8, length(fwidth(p * 35.0))));
    float convection = cloud(p * 7.0) - 0.5;
    ALBEDO = mix(photosphere.rgb, vec3(1.0), 0.12 * toward_eye) * limb * (1.0 + 0.12 * fine + 0.08 * convection);
}
