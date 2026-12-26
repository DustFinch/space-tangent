// SPDX-License-Identifier: GPL-2.0-or-later
shader_type spatial;
render_mode unshaded, cull_front, depth_test_disabled, depth_draw_never, shadows_disabled, fog_disabled;
uniform sampler2D depth_texture : hint_depth_texture, filter_nearest, repeat_disable;
uniform vec3 volume_eye;
uniform int shape = 0;
uniform int samples = 64;
uniform float radius_scene = 1.0;
uniform float clip_near = 0.02;
uniform float clip_far = 12000.0;
varying vec3 local_point;
varying vec3 view_point;

uniform sampler3D noise_map : filter_linear, repeat_enable;
uniform float pixel_angle;
uniform float pulse;
uniform bool show_stars = true;

float bell(float x) { return exp(-x*x); }
vec4 lattice(vec3 p) { return textureLod(noise_map, p / 64.0, 0.0) - 0.5; }

// Turbulence lives in object space. Its high frequencies do not move with the eye.
vec4 weather(vec3 p) {
    vec4 warp = lattice(p * 4.5 + 13.41);
    vec3 q = p + 0.105 * warp.xyz;
    vec4 n = 0.56 * warp + 0.49 * lattice(q.yzx * 10.1);
    n += 0.32 * lattice(q.zxy * 22.7 + n.xyz);
    n += 0.22 * lattice(q * 46.5 - n.yzw);
    if (samples >= 64) n += 0.16 * lattice(q.yxz * 99.3 + n.zxy);
    if (samples >= 96) n += 0.105 * lattice(q.zyx * 192.3);
    return n;
}

// RGB is radiance per unit length. The fourth channel is total extinction.
vec4 planetary(vec3 p, vec4 n) {
    vec3 q = p + n.xyz * 0.073;
    float r = length(q.xy);
    float d = length(q);
    float rim;
    float gas;
    float knots;
    if (shape == 0) {
        float ellipse = length(q.xy * vec2(0.90, 1.08));
        float tube = length(vec2(ellipse - 0.55, q.z * 0.76));
        float skin = length(q / vec3(0.69,0.59,0.78));
        gas = 0.55 * bell(tube / 0.128) + 0.62 * bell((tube - 0.097) / 0.039);
        gas += 0.24 * bell((skin - 0.88) / 0.089) + 0.085 * bell(d * 2.4);
        gas += 0.085 * bell((skin - 1.19) / 0.078);
        rim = smoothstep(0.455, 0.66, ellipse + 0.16*n.w);
        vec2 spoke = q.xy / max(0.01, ellipse);
        knots = smoothstep(0.17,0.38, lattice(vec3(spoke * 29.0, q.z * 12.0)).r) * bell((ellipse-0.54)/0.101);
    } else if (shape == 1) {
        // Two unequal hollow bubbles and a faint outer shock front.
        vec3 lobe = q - vec3(0.16*q.z, 0.07*q.x, sign(q.z)*0.327);
        float bubble = length(lobe / vec3(0.41 + 0.11*q.z,0.34,0.437));
        float veil = length(q / vec3(0.57,0.46,0.84));
        gas = 0.69 * bell((bubble - 0.94)/0.16) + 0.25 * bell((veil-0.94)/0.094);
        gas += 0.48 * bell((r-0.215)/0.088) * bell(q.z/0.145) + 0.11 * bell(bubble);
        rim = smoothstep(0.95,1.20,bubble + 0.31*n.w + 0.17*abs(q.z));
        knots = smoothstep(0.13,0.43,n.y) * bell((bubble-1.0)/0.16);
    } else {
        float shell = length(q / vec3(0.9,0.7,1.0));
        gas = bell((shell - 0.7) / 0.10);
        rim = smoothstep(0.60, 0.78, shell);
        knots = 0.0;
    }
    float threads = bell((n.x - n.y + 0.07) * 13.0);
    float density = gas * exp(2.7*n.z) * (0.68 + 1.1 * threads);
    vec3 hue = mix(vec3(0.07,0.80,1.0), vec3(1.0,0.14,0.18), rim);
    hue += vec3(0.53,0.22,0.01) * bell((rim-0.73)*4.0);
    float shade = exp(-1.7 * knots - 0.83*max(0.0,lattice(p*7.0).y));
    return vec4(hue * density * shade * 5.3, density * 3.4 + knots * 9.0);
}

// Distances to irregular, finite three-dimensional dust structures.
float stem(vec3 p, vec3 base, vec3 tip, float r0, float r1) {
    vec3 axis = tip - base;
    float t = clamp(dot(p-base,axis) / dot(axis,axis),0.0,1.0);
    return length(p - mix(base,tip,t)) - mix(r0,r1,t);
}

float dust_distance(vec3 q) {
    if (shape == 3) {
        float lane = stem(q, vec3(0.73,0.42,0.23),vec3(0.09,0.035,0.14),0.24,0.051);
        float fork = stem(q, vec3(0.63,0.42,0.16),vec3(-0.15,0.35,0.21),0.20,0.049);
        return min(min(lane,fork),length((q - vec3(-0.28,-0.65,0.18))*vec3(0.59,1.5,1.1))-0.21);
    }
    if (shape == 4) {
        float bank = q.y + 0.32 - 0.14*q.x + 0.93*abs(q.z - 0.05);
        float neck = stem(q, vec3(0.02,-0.40,0.04),vec3(0.13,0.15,0.03),0.26,0.143);
        float crown = stem(q, vec3(0.14,0.16,0.02),vec3(-0.06,0.29,0.04),0.148,0.13);
        float muzzle = stem(q, vec3(-0.07,0.26,0.04),vec3(-0.27,0.15,0.06),0.116,0.058);
        float ear = stem(q,vec3(-0.025,0.33,0.04),vec3(-0.095,0.515,0.02),0.067,0.015);
        return min(bank,min(min(neck,crown),min(muzzle,ear)));
    }
    // The flight corridor threads between the left and middle pillars.
    float left = stem(q,vec3(-0.54,-0.60,0.08),vec3(-0.21,0.43,0.07),0.19,0.093);
    float spur = stem(q,vec3(-0.31,0.16,0.09),vec3(-0.11,0.49,0.05),0.096,0.028);
    float middle = stem(q,vec3(-0.05,-0.69,-0.08),vec3(0.13,0.13,-0.09),0.156,0.079);
    float right = stem(q,vec3(0.29,-0.56,0.21),vec3(0.47,-0.055,0.14),0.16,0.065);
    float bank = q.y + 0.53 + 0.6*abs(q.z) - 0.13*q.x;
    return min(bank,min(min(left,spur),min(middle,right)));
}

vec4 nursery(vec3 p, vec4 n) {
    vec3 q = p + n.xyz * 0.139 + 0.032 * sin(p.yzx * 11.0 + n.zxy);
    float edge = dust_distance(q);
    vec3 lamp = shape == 3 ? vec3(-0.025,0.0,0.0) : vec3(0.32,0.77,-0.36);
    vec3 delta = lamp - q;
    float falloff = 1.0 / (1.0 + 5.0 * dot(delta,delta));
    // Short, coarser optical-depth integral toward the ionising stars. This also
    // darkens the lee side when an illuminated cloud is seen from behind.
    float tau = 0.0;
    for (int i=1;i<=4;i++) {
        float u = float(i) * 0.13;
        float dist = dust_distance(q + delta*u*u);
        tau += (1.0-smoothstep(-0.024,0.028,dist)) * u;
    }
    float light = exp(-tau * 4.0);
    float dust = 1.0-smoothstep(-0.045,0.022,edge);
    float skin = bell((edge - 0.018)/0.026);
    float wisps = exp(3.6 * n.w) * (0.46 + 0.81 * bell(n.y*9.0));
    vec3 glow;
    float gas;
    if (shape == 3) {
        float arc = length(q * vec3(0.91,1.28,1.04)) - 0.48 - 0.19*sin(q.x*6.0);
        float cavity = length(q-lamp);
        gas = (0.42*bell(arc/0.125) + 0.16*bell(q.z*2.7)) * smoothstep(0.07,0.24,cavity);
        glow = mix(vec3(0.94,0.12,0.26),vec3(0.31,0.33,1.0),smoothstep(-0.2,0.5,q.y+n.x));
        glow = glow * gas + vec3(0.64,0.87,1.0) * (0.34*bell(cavity*5.2) + 0.18*bell(arc*23.0)*falloff);
    } else if (shape == 4) {
        gas = (0.61+0.29*q.y) * bell((q.z + 0.32 + q.y*0.16)/0.17);
        glow = vec3(1.0,0.14,0.24) * gas + vec3(0.12,0.25,0.58)*bell(length(q-vec3(0.51,-0.24,0.1))*5.0);
    } else {
        gas = 0.51 * bell((q.z + 0.39)/0.24);
        glow = mix(vec3(0.18,0.53,0.82),vec3(0.99,0.42,0.085),smoothstep(0.18,0.85,abs(q.x)-q.y+n.x)) * gas;
    }
    vec3 emission = glow * (1.0-dust) * (0.78+1.6*falloff) * (0.34+0.66*light);
    vec3 rim = shape == 4 ? vec3(0.85,0.26,0.15) : vec3(1.0,0.68,0.32);
    emission += rim * skin * (0.13+1.5*light) * (0.36+1.4*falloff);
    emission += vec3(0.38,0.18,0.085) * dust * (0.59+light);
    return vec4(4.5*emission*wisps, 1.8*gas*wisps + dust*(14.0+17.0*wisps));
}
vec4 remnant(vec3 p, vec4 n) {
    vec3 q = p + 0.19*n.xyz;
    float r = length(q*vec3(1.38,1.14,1.59));
    float shell = bell((r-0.77)/0.139);
    vec3 surface = p/max(0.05,length(p));
    vec4 cells = lattice(surface * 5.2 + n.xyz*0.41);
    float strand = bell(17.0*(cells.x - cells.y));
    float fibre = bell(19.0*(n.y + n.w));
    float web = (0.072+2.6*strand+0.43*fibre)*shell*exp(3.1*n.z);
    vec3 axis = normalize(vec3(-0.52,0.82,0.47));
    float axial = dot(axis,p);
    float radial = length(p-axis*axial);
    float disc = bell(axial*15.0)*bell((radial-0.14)*14.0);
    float jets = bell(radial*42.0)*bell(axial*3.1);
    vec3 blue = vec3(0.16,0.48,0.99)*(0.86*bell(r*2.15) + 2.3*jets + 0.72*disc);
    vec3 tint = mix(vec3(0.81,0.11,0.065),vec3(1.0,0.71,0.38),smoothstep(-0.24,0.39,n.w));
    return vec4(3.0*blue+5.0*web*tint, 2.6*web+0.22*shell);
}

vec4 eye_shell(vec3 p, vec4 n) {
    vec3 q = p + n.xyz*0.093;
    float r = length(q.xy*vec2(0.92,1.05));
    float disc = bell((q.z+q.y*0.43)*5.5);
    float inner = bell((r-0.37)/0.135)*disc;
    float outer = bell((r-0.60-0.09*q.y)/0.10)*bell((q.z-q.y*0.63)*7.0);
    float halo = bell((length(q)-0.77)*23.0);
    float tails = lattice(vec3(q.xy/max(0.03,r)*58.0,q.z*7.0)).r;
    float knots = smoothstep(0.13,0.37,tails)*bell((r-0.48)/0.09)*disc;
    float threads = 0.7+0.65*bell(14.0*n.z);
    vec3 hue = mix(vec3(0.065,0.35,1.0),vec3(0.11,0.93,0.87),smoothstep(0.14,0.38,r));
    vec3 light = hue*(inner+0.36*bell(length(q)*3.0));
    light += vec3(1.0,0.23,0.07)*(outer+0.21*halo+0.32*inner);
    return vec4(4.1*light*threads*exp(2.4*n.w), 2.7*(inner+outer)+0.4*halo+15.0*knots);
}

vec4 rosette(vec3 p, vec4 n) {
    vec3 q = p+0.19*n.xyz;
    float angle = atan(q.y,q.x+0.00001);
    float r = length(q.xy) + 0.067*sin(5.0*angle+q.z*6.0)+0.052*sin(8.0*angle+q.y);
    float folds = bell((r-0.52)/0.205)*bell(q.z*3.1);
    float heart = bell((r-0.32)/0.071) * bell(q.z*5.0);
    float dust = folds * smoothstep(0.06,0.31,n.w+0.064*sin(18.0*angle));
    float gas = (folds+heart) * exp(3.9*n.x);
    vec3 hue = mix(vec3(1.0,0.14,0.26),vec3(1.0,0.52,0.22),smoothstep(0.0,0.47,n.y));
    vec3 light = hue*gas*exp(-dust*4.6) + vec3(0.11,0.52,0.91)*(heart+0.21*bell(length(q)*3.0));
    return vec4(2.75*light, 1.93*gas+19.0*dust);
}

vec4 source_at(vec3 p) {
    float r2 = dot(p,p);
    if (r2 >= 0.98) return vec4(0.0);
    if (shape == 0 && abs(p.z) > 0.89) return vec4(0.0);
    if (shape == 1 && dot(p.xy,p.xy) > 0.545) return vec4(0.0);
    if (shape == 6 && r2 > 0.90) return vec4(0.0);
    vec4 n = weather(p + 3.13*float(shape));
    vec4 field;
    if (shape <= 2) field = planetary(p,n);
    else if (shape <= 5) field = nursery(p,n);
    else if (shape == 6) field = remnant(p,n);
    else if (shape == 7) field = eye_shell(p,n);
    else field = rosette(p,n);
    return field * (1.0 - smoothstep(0.71,0.98,r2));
}

// Resolve a hot core analytically, even when it is narrower than one march step.
vec3 emitter(vec3 p, vec3 ray, float size, float start, float stop, inout float at) {
    vec3 delta = p - volume_eye;
    float along = dot(delta,ray);
    if (along < start || along > stop) return vec3(0.0);
    float width = max(size, pixel_angle * along * 0.74);
    float d = length(delta - along*ray) / width;
    if (d > 25.0) return vec3(0.0);
    at = min(at,along);
    return vec3(1.6,1.7,1.9)*bell(d) + vec3(0.19,0.43,0.82)*exp(-d*0.25);
}
// Sample fixed stellar associations on two spherical layers. Project candidate stars
// onto the ray so that their cores stay round at oblique angles. A gap at cell edges
// keeps a star from popping between neighbours.
vec3 association(vec3 ray, vec3 closest, float b, float radius, float far, inout float at) {
    float chord = radius*radius - dot(closest,closest);
    if (chord <= 0.0) return vec3(0.0);
    float along = sqrt(chord) - b;
    if (along <= 0.0 || along >= far) return vec3(0.0);
    vec3 surface = closest + ray * sqrt(chord);
    vec3 cell = floor(surface * 24.0);
    vec4 seed = lattice(cell + 0.5);
    if (seed.a < 0.27) return vec3(0.0);
    vec3 pos = (cell + 0.5 + 0.58*seed.xyz) / 24.0;
    if (abs(length(pos)-radius) > 0.014) return vec3(0.0);
    vec3 delta = pos - volume_eye;
    float t = dot(delta, ray);
    if (t <= 0.0 || t >= far) return vec3(0.0);
    float d = length(delta-t*ray)/max(0.00052,min(0.003,pixel_angle*t*0.49));
    float brightness = smoothstep(0.27,0.5,seed.a) * smoothstep(0.02,0.26,chord);
    brightness *= 1.0-smoothstep(0.005,0.011,length(surface-pos));
    if (brightness <= 0.0 || d > 5.0) return vec3(0.0);
    at = t;
    vec3 tint = mix(vec3(0.52,0.72,1.0),vec3(1.0,0.77,0.51),seed.g+0.5);
    return tint * brightness * (1.72*bell(d) + 0.14*bell(d*0.38));
}

void vertex() {
    local_point = VERTEX;
    view_point = (MODELVIEW_MATRIX * vec4(VERTEX, 1.0)).xyz;
}
void fragment() {
    vec3 ray = normalize(local_point - volume_eye);
    float b = dot(volume_eye, ray);
    vec3 closest = volume_eye - ray*b;
    float disc = 1.0 - dot(closest, closest);
    if (disc <= 0.0) discard;
    float near = max(0.0, -b - sqrt(disc));
    float far = -b + sqrt(disc);
    float depth = textureLod(depth_texture, SCREEN_UV, 0.0).r;
    if (depth > 0.0) {
        float view_depth = clip_near * clip_far / (clip_near + (clip_far - clip_near) * depth);
        float surface_distance = view_depth / max(0.00001, -normalize(view_point).z) / radius_scene;
        far = min(far, surface_distance);
    }
    if (far <= near) discard;
    float star_depth = far;
    vec3 star = vec3(0.0);
    if (shape == 3 || shape == 8) {
        float s = shape == 3 ? 1.0 : 3.9;
        star += emitter(vec3(-0.049,0.022,0.021)*s,ray,0.0058,near,far,star_depth);
        star += emitter(vec3(-0.014,0.029,-0.009)*s,ray,0.0048,near,far,star_depth);
        star += emitter(vec3(-0.005,-0.012,0.005)*s,ray,0.0067,near,far,star_depth);
        star += emitter(vec3(-0.043,-0.026,0.017)*s,ray,0.0042,near,far,star_depth);
    } else if (shape == 6) {
        star = (0.8+1.6*pulse)*emitter(vec3(0.0),ray,0.005+0.003*pulse,near,far,star_depth);
    } else if (shape <= 2 || shape == 7) {
        star = emitter(vec3(0.0),ray,0.0045,near,far,star_depth);
    }
    float cluster_depth = far;
    vec3 cluster = vec3(0.0);
    if (show_stars) {
        cluster = association(ray,closest,b,0.89,far,cluster_depth);
        if (dot(cluster,cluster)==0.0) cluster = association(ray,closest,b,0.57,far,cluster_depth);
    }
    float cluster_visibility = 1.0;
    int count = clamp(int(ceil(float(samples) * min(1.0,(far-near)*0.81))),16,96);
    float width = (far-near)/float(count);
    float jitter = fract(52.982 * fract(dot(FRAGCOORD.xy,vec2(0.06711,0.005838))));
    vec3 light = vec3(0.0);
    float transmission = 1.0;
    float star_visibility = 1.0;
    for (int step=0; step<96; step++) {
        if (step>=count || transmission<0.003) break;
        float t = near + (float(step)+0.33+0.34*jitter)*width;
        vec4 source = source_at(closest + ray*(b+t));
        float absorbed = 1.0-exp(-source.a*width);
        light += transmission * source.rgb / max(source.a,0.00001) * absorbed;
        transmission *= 1.0-absorbed;
        if (t <= cluster_depth) cluster_visibility = transmission;
        if (t <= star_depth) star_visibility = transmission;
    }
    // Retain colour in illuminated cavities before adding the point sources.
    if (shape == 3) light = 0.9*light/(1.0+1.04*max(light.r,max(light.g,light.b)));
    if (shape == 4 || shape == 5 || shape == 6) light = 1.08*light/(1.0+0.52*light);
    light += star_visibility * star + cluster_visibility * cluster;
    float opacity = max(1.0-transmission, min(1.0,max(light.r,max(light.g,light.b))));
    if (opacity < 0.0001) discard;
    ALBEDO = light / opacity;
    ALPHA = opacity;
}
