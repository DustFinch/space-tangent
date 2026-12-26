// SPDX-License-Identifier: GPL-2.0-or-later
float cloud_hash(vec3 lattice) {
    lattice = fract(lattice * 0.3183099 + vec3(0.13, 0.27, 0.41));
    return fract(17.0 * lattice.x * lattice.y * lattice.z * (lattice.x + lattice.y + lattice.z));
}

float cloud_noise(vec3 position) {
    vec3 corner = floor(position);
    vec3 weight = fract(position);
    weight *= weight * (3.0 - 2.0 * weight);
    float first = mix(
        mix(cloud_hash(corner), cloud_hash(corner + vec3(1.0, 0.0, 0.0)), weight.x),
        mix(cloud_hash(corner + vec3(0.0, 1.0, 0.0)), cloud_hash(corner + vec3(1.0, 1.0, 0.0)), weight.x),
        weight.y);
    float second = mix(
        mix(cloud_hash(corner + vec3(0.0, 0.0, 1.0)), cloud_hash(corner + vec3(1.0, 0.0, 1.0)), weight.x),
        mix(cloud_hash(corner + vec3(0.0, 1.0, 1.0)), cloud_hash(corner + vec3(1.0, 1.0, 1.0)), weight.x),
        weight.y);
    return mix(first, second, weight.z);
}
