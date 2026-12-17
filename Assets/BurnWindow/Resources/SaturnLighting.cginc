#ifndef BURNWINDOW_SATURN_LIGHTING
#define BURNWINDOW_SATURN_LIGHTING

float3 _SaturnCenter;
float3 _SaturnSun;
float _SaturnScale;
float _SaturnRadius;

float3 SaturnOblate(float3 p)
{
    return float3(p.x, p.y / .91, p.z);
}

float SaturnSunlight(float3 fromCenter)
{
    float3 position = SaturnOblate(fromCenter);
    float3 sun = normalize(SaturnOblate(_SaturnSun));
    float along = dot(position, sun);
    if (along >= 0.0)
        return 1.0;

    float impact = length(position - sun * along);
    return smoothstep(_SaturnRadius - .018, _SaturnRadius + .026, impact);
}

float3 SaturnLocalDrift(float3 world, float time)
{
    // In the co-orbiting frame, the inner lanes move ahead of the outer lanes.
    world.z -= clamp(world.x * .00055, -.50, .50) * time;
    return world;
}

#endif
