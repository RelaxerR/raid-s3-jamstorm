#ifndef SECOND_CATCH_OCEAN_SURFACE_INCLUDED
#define SECOND_CATCH_OCEAN_SURFACE_INCLUDED

float4 _WaveDirections[4];
float4 _WaveSettings[4];
float4 _FieldCenter;
float4 _AmplitudeField;
float4 _WakeData[4];
float4 _WakeMotion[4];
float _WakeCount;

float AmplitudeScale(float2 worldXZ)
{
    float t = saturate((distance(worldXZ, _FieldCenter.xz) - _AmplitudeField.x)
        / max(0.01, _AmplitudeField.y - _AmplitudeField.x));
    return lerp(_AmplitudeField.z, _AmplitudeField.w, t * t * (3.0 - 2.0 * t));
}

float3 SampleSurface(float3 origin)
{
    float3 p = origin;
    float scale = _WaveHeight * AmplitudeScale(origin.xz);
    float2 delta = origin.xz - _FieldCenter.xz;
    float radius = sqrt(dot(delta, delta) + 0.25);
    [unroll]
    for (int waveIndex = 0; waveIndex < 4; waveIndex++)
    {
        float4 wave = _WaveDirections[waveIndex];
        float4 settings = _WaveSettings[waveIndex];
        float k = 6.2831853 / wave.z;
        float phase = k * radius + _WaveTime * sqrt(9.81 * k) * _WaveSpeed * settings.x + settings.y;
        p.y += scale * wave.w * (sin(phase) + _Steepness * 0.25 * sin(2.0 * phase));
    }
    return p;
}

float OceanWakeFoam(float2 positionXZ)
{
    float wakeFoam = 0.0;
    [unroll]
    for (int wakeIndex = 0; wakeIndex < 4; wakeIndex++)
    {
        if (wakeIndex < _WakeCount)
        {
            float4 wake = _WakeData[wakeIndex];
            float4 motion = _WakeMotion[wakeIndex];
            float2 delta = positionXZ - wake.xy;
            float2 direction = normalize(motion.xy + float2(0.0001, 0.0001));
            float behind = -dot(delta, direction);
            float lateral = delta.x * direction.y - delta.y * direction.x;
            float radius = max(wake.z, 0.2);
            float speedFactor = saturate(motion.z * 0.45);
            float trail = exp(-(lateral * lateral) / (radius * radius * 0.32))
                        * exp(-max(behind, 0.0) / (radius * 3.5))
                        * smoothstep(0.1, 0.65, behind) * speedFactor;
            float distanceToObject = length(delta);
            float ring = (0.5 + 0.5 * sin(distanceToObject * 3.4 - _Time.y * (1.5 + motion.z)))
                       * exp(-distanceToObject / (radius * 2.2)) * speedFactor * 0.25;
            wakeFoam = max(wakeFoam, (trail * 0.85 + ring) * wake.w);
        }
    }
    return wakeFoam;
}

#endif
