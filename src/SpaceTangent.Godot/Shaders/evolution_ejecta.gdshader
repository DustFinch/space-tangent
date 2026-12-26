// SPDX-License-Identifier: GPL-2.0-or-later
shader_type spatial;
render_mode unshaded, cull_disabled, blend_add, depth_draw_never, shadows_disabled;

// A translucent expanding envelope in the illustrative scene. No wall-clock time.
uniform float strength;
uniform float phase;
varying vec3 radial;

float filament(vec3 p) {
    return sin(p.x*11.0+sin(p.y*18.0))*sin(p.z*17.0-p.y*8.0+sin(p.x*21.0));
}

void vertex() {
    radial = normalize(VERTEX);
    VERTEX *= 1.0 + .026*filament(radial) + .18*radial.y*radial.y;
}

void fragment() {
    vec3 n = normalize(radial);
    float limb = 1.0-abs(dot(normalize(NORMAL),VIEW));
    float clump = .57 + .21*filament(n*2.7) + .15*filament(n*6.0) + .17*filament(n);
    float edge = smoothstep(.15, .84, limb);
    vec3 gas = mix(vec3(.12,.67,1.0),vec3(1.0,.22,.11),edge);
    ALBEDO = mix(vec3(1.0,.42,.13),gas,smoothstep(.04,.57,phase));
    ALPHA = strength * clump * (.052+.51*edge) * (1.0-smoothstep(.72,1.0,limb));
}
