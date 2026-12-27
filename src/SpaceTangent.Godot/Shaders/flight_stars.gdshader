// SPDX-License-Identifier: GPL-2.0-or-later
shader_type spatial;
render_mode unshaded, cull_disabled, depth_draw_never, blend_add, fog_disabled, shadows_disabled;

uniform vec3 eye;
uniform vec3 look;
uniform vec3 east;
uniform vec3 north;
uniform vec2 screen_size;
uniform float tangent;
uniform float gain;
uniform int excluded = -1;
varying vec3 tint;
varying float strength;

void vertex() {
    vec3 d = INSTANCE_CUSTOM.xyz - eye;
    float depth = dot(d, look);
    float focal = .5 * screen_size.y / tangent;
    float magnitude = floor(INSTANCE_CUSTOM.w) * .01 +
        5.0 * log(max(.000001, length(d))) / log(10.0);
    float color_index = fract(INSTANCE_CUSTOM.w);
    tint = mix(vec3(.53,.73,1.), vec3(1.,.98,.91), smoothstep(.02,.38,color_index));
    tint = mix(tint, vec3(1.,.48,.21), smoothstep(.38,.93,color_index));
    strength = gain * (1.0 - smoothstep(3.,10.,magnitude)) * 1.24;
    float radius = 3.8 + 8.0 * (1.0 - smoothstep(-3.,6.,magnitude));
    vec2 center = vec2(dot(d, east), dot(d, north)) * focal / max(.000001,depth);
    vec2 clip_xy = (center + VERTEX.xy * 2. * radius) * 2. / screen_size;
    clip_xy.y *= sign(PROJECTION_MATRIX[1][1]);
    POSITION = depth > .000001 && INSTANCE_ID != excluded && strength > .001 ?
        vec4(clip_xy,.9999,1.) : vec4(3.,3.,.5,1.);
}

void fragment() {
    vec2 q = UV * 2. - 1.;
    float r2 = dot(q,q);
    ALBEDO = tint * strength * (1.15 * exp(-24.*r2) + .09 * exp(-5.*r2));
    ALPHA = 1.;
}
