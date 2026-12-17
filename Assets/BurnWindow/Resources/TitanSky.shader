Shader "BurnWindow/TitanSky"
{
    Properties
    {
        _Environment ("Titan environment", Float) = 0
        _Horizon ("Horizon", Color) = (.66,.44,.277,1)
        _EnvironmentSun ("Diffuse light direction", Vector) = (-.46,.27,.85,0)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            float _Environment;
            fixed4 _Horizon;
            float3 _EnvironmentSun;

            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            Varyings Vert(appdata_base input)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.direction = mul((float3x3)unity_ObjectToWorld, input.vertex.xyz);
                return output;
            }

            float Hash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float Noise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(cell), Hash(cell + float2(1, 0)), f.x),
                    lerp(Hash(cell + float2(0, 1)), Hash(cell + 1), f.x), f.y);
            }

            float3 DuneSky(float3 ray)
            {
                float elevation = max(0.0, ray.y);
                float3 color = lerp(_Horizon.rgb, float3(.42, .243, .151), smoothstep(0.0, .58, elevation));
                float day = saturate(dot(ray, normalize(float3(-.46, .27, .85))));
                float light = pow(day, 16.0);
                color += light * float3(.28, .205, .094);
                color += pow(day, 820.0) * float3(.17, .133, .070);

                float drift = _Time.y * .0018;
                float2 air = ray.xz / (.34 + elevation) + float2(drift, -drift * .6);
                float low = Noise(air * float2(3.2, 7.8) + elevation * 3.2);
                float high = Noise(air * float2(7.2, 22.0) + 9.0);
                float bands = smoothstep(.35, .75, .70 * low + .30 * high);
                color -= bands * smoothstep(.025, .25, elevation) * float3(.12, .09, .071);
                return lerp(color, _Horizon.rgb, smoothstep(.0, .15, -ray.y));
            }

            float3 RegionalSky(float3 ray)
            {
                float y = max(0.0, ray.y);
                float storm = step(2.5, _Environment) * (1.0 - step(3.5, _Environment));
                float dust = step(3.5, _Environment) * (1.0 - step(4.5, _Environment));
                float3 zenith = _Horizon.rgb * lerp(float3(.66, .57, .56), float3(.45, .47, .53), storm);
                float3 color = lerp(_Horizon.rgb, zenith, smoothstep(.015, .58, y));
                float day = saturate(dot(ray, normalize(_EnvironmentSun)));
                color += (pow(day, 18.0) * .25 + pow(day, 990.0) * .09) *
                    float3(1.0, .73, .40) * (1.0 - storm * .46);
                float2 air = ray.xz / (.20 + y) + float2(_Time.y * .003, 0.0);
                float cloud = .70 * Noise(air * float2(3.2, 5.4) + y * 5.4) +
                    .30 * Noise(air * float2(9.4, 14.5) - 18.0);
                float ceiling = smoothstep(.02, lerp(.34, .14, storm), y);
                color *= 1.0 - smoothstep(.32, .76, cloud) * ceiling * lerp(.27, .55, storm);
                float front = smoothstep(.47, .69, cloud + ray.x * .12) * smoothstep(.015, .30, y);
                color = lerp(color, _Horizon.rgb * float3(.69, .57, .47), dust * front * .47);
                return lerp(color, _Horizon.rgb, smoothstep(0.0, .15, -ray.y));
            }

            fixed4 Frag(Varyings input) : SV_Target
            {
                float3 ray = normalize(input.direction);
                if (_Environment > 1.5)
                    return fixed4(RegionalSky(ray), 1);
                if (_Environment > .5)
                    return fixed4(DuneSky(ray), 1);
                float elevation = max(ray.y, 0.0);
                float highSky = smoothstep(0.0, 0.90, elevation);
                float3 horizon = float3(0.82, 0.50, 0.31);
                float3 zenith = float3(0.43, 0.17, 0.12);
                float3 color = lerp(horizon, zenith, highSky);
                float3 sunDirection = normalize(float3(-0.62, 0.34, 0.69));
                float glow = pow(saturate(dot(ray, sunDirection)), 5.0);
                color += glow * float3(0.22, 0.15, 0.05) * lerp(0.55, 1.0, elevation);
                color += pow(saturate(dot(ray, sunDirection)), 190.0) * float3(0.30, 0.20, 0.08);

                float3 centerDirection = normalize(float3(0.47, 0.24, 0.84));
                float3 basisX = normalize(cross(float3(0, 1, 0), centerDirection));
                float3 basisY = cross(centerDirection, basisX);
                float facing = dot(ray, centerDirection);
                float2 planet = float2(dot(ray, basisX), dot(ray, basisY)) / max(0.05, facing);
                float diskRadius = length(planet);
                float disk = (1.0 - smoothstep(0.121, 0.132, diskRadius)) * step(0.1, facing);

                float2 ringUV = float2(dot(planet, float2(0.91, 0.415)), dot(planet, float2(-0.415, 0.91)));
                float ringDistance = length(float2(ringUV.x, ringUV.y * 3.2));
                float bands = smoothstep(0.150, 0.162, ringDistance) * (1.0 - smoothstep(0.279, 0.293, ringDistance));
                bands *= (0.55 + 0.21 * sin(ringDistance * 172.0) + 0.18 * sin(ringDistance * 480.0));
                bands *= step(0.1, facing);
                float ringStrength = bands * lerp(1.0 - disk, 1.0, step(ringUV.y, 0.0));

                float striation = sin(ringUV.y * 133.0 + 0.8 * Noise(planet * 64.0));
                float diskLight = 0.32 + 0.68 * smoothstep(-0.15, 0.14, -planet.x + planet.y * 0.8);
                float3 saturn = lerp(float3(0.95, 0.55, 0.28), float3(1.0, 0.80, 0.46), diskLight);
                saturn += striation * float3(0.065, 0.050, 0.019);
                color = lerp(color, saturn, 0.53 * disk);
                color = lerp(color, float3(1.0, 0.78, 0.47), ringStrength * 0.46);

                float drift = _Time.y * 0.0018;
                float2 air = ray.xz / (0.38 + elevation) + float2(drift, -drift * 0.6);
                float clouds = 0.58 * Noise(air * float2(4.0, 10.0) + elevation * 3.0);
                clouds += 0.28 * Noise(air * float2(8.8, 29.0) + float2(elevation * 6.0, 17.0));
                clouds += 0.14 * Noise(air * float2(19.0, 66.0) + 7.0);
                float veil = smoothstep(0.34, 0.72, clouds) * smoothstep(-0.06, 0.13, ray.y);
                color = lerp(color, float3(0.89, 0.48, 0.24) + glow * float3(0.10, 0.13, 0.04), veil * 0.41);
                color = lerp(color, horizon, smoothstep(0.035, 0.33, -ray.y));
                return fixed4(color, 1);
            }
            ENDCG
        }
    }
}
