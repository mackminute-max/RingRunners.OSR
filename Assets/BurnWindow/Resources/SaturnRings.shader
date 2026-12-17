Shader "BurnWindow/SaturnRings"
{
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
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "SaturnLighting.cginc"

            float _RingProfile;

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
                p = frac(p * float2(.1031, .11369));
                p += dot(p, p.yx + 33.33);
                return frac((p.x + p.y) * p.x);
            }

            float Noise(float2 p)
            {
                float2 cell = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(cell), Hash(cell + float2(1, 0)), f.x),
                    lerp(Hash(cell + float2(0, 1)), Hash(cell + 1), f.x), f.y);
            }

            float Band(float r, float low, float high, float feather)
            {
                return smoothstep(low, low + feather, r) * (1.0 - smoothstep(high - feather, high, r));
            }

            float Wave(float phase)
            {
                return cos(phase) * (1.0 - smoothstep(.50, 2.8, fwidth(phase)));
            }

            float3 Space(float3 ray)
            {
                float2 angular = float2(atan2(ray.z, ray.x), asin(clamp(ray.y, -1.0, 1.0)));
                float2 cells = angular * float2(117.0, 126.0);
                float2 cell = floor(cells);
                float seed = Hash(cell);
                float2 offset = float2(Hash(cell + 12.14), Hash(cell - 8.18));
                float distanceToStar = length(frac(cells) - lerp(.19, .81, offset));
                float footprint = clamp(length(fwidth(cells)) * .38, .018, .13);
                float size = lerp(.032, .105, seed * seed);
                float star = (1.0 - smoothstep(size * .48, size + footprint, distanceToStar)) * step(.963, seed);
                return float3(.006, .009, .017) + star * lerp(float3(.67, .77, .95), float3(.96, .84, .67), offset.x) * .77;
            }

            float3 Planet(float3 hit, float3 ray)
            {
                float3 sphere = normalize(SaturnOblate(hit));
                float3 normal = normalize(SaturnOblate(sphere));
                float latitude = sphere.y;
                float longitude = atan2(sphere.z, sphere.x);
                float flow = Noise(float2(longitude * 6.2, latitude * 86.0)) - .5;
                float jets = Wave(latitude * 39.0 + flow * .49) * .61 +
                    .25 * Wave(latitude * 92.0 + flow * .67) + .14 * Wave(latitude * 181.0 - flow);
                float belts = smoothstep(-.43, .54, jets);
                float cream = Noise(float2(longitude * 10.0, latitude * 114.0));
                float3 clouds = lerp(float3(.62, .404, .244), float3(.97, .84, .66), belts);
                clouds = lerp(clouds, float3(.60, .61, .67), smoothstep(.68, .92, abs(latitude)) * .71);
                clouds *= .94 + .10 * cream;
                float sunAngle = dot(normal, _SaturnSun);
                float diffuse = pow(saturate(sunAngle), .58);
                float rim = pow(1.0 - saturate(dot(normal, -ray)), 3.0) * smoothstep(-.02, .49, sunAngle);
                return clouds * (.057 + .97 * diffuse) + rim * float3(.17, .21, .23);
            }

            fixed4 Frag(Varyings input) : SV_Target
            {
                float3 ray = normalize(input.direction);
                float3 toEye = _WorldSpaceCameraPos * _SaturnScale - _SaturnCenter;
                float3 eyeOblate = SaturnOblate(toEye);
                float3 rayOblate = SaturnOblate(ray);
                float a = dot(rayOblate, rayOblate);
                float b = dot(eyeOblate, rayOblate);
                float discriminant = b * b - a * (dot(eyeOblate, eyeOblate) - _SaturnRadius * _SaturnRadius);
                float planetDistance = 1e4;
                float3 color = Space(ray);
                if (discriminant > 0.0 && b < 0.0)
                {
                    planetDistance = (-b - sqrt(discriminant)) / a;
                    color = Planet(toEye + ray * planetDistance, ray);
                }

                float ringDistance = abs(ray.y) > 1e-5 ? -toEye.y / ray.y : 0.0;
                if (ringDistance > .001 && ringDistance < planetDistance)
                {
                    float3 ringPoint = toEye + ray * ringDistance;
                    float r = length(ringPoint.xz) / _SaturnRadius;
                    float width = max(.002, min(.014, fwidth(r)));
                    float c = Band(r, 1.236, 1.526, width);
                    float bRing = Band(r, 1.526, 1.949, width);
                    float aRing = Band(r, 2.033, 2.27, width) * (1.0 - .72 * Band(r, 2.211, 2.222, width));
                    float division = .15 * Band(r, 1.949, 2.033, width) + .17 * Band(r, 1.997, 2.009, width);
                    float fRing = Band(r, 2.311, 2.333, width);
                    float distantMainRings = _RingProfile > 4.5 ? .74 : 1.0;
                    float banding = .76 + .16 * Wave(r * 278.0) + .08 * Wave(r * 719.0);
                    float mottling = .68 + .32 * Noise(ringPoint.xz * float2(126.0, 87.0));
                    float density = ((.23 * c + .71 * bRing + .52 * aRing + division) * distantMainRings + .41 * fRing) *
                        banding * mottling;
                    // Only unresolved distant grains are represented by this optical-density layer.
                    float nearDistance = ringDistance / max(_SaturnScale, 1e-6);
                    float unresolved = smoothstep(520.0, 2050.0, nearDistance);
                    float light = SaturnSunlight(ringPoint);
                    float forward = pow(saturate(dot(ray, _SaturnSun)), 3.0);
                    float faceLight = dot(ray, float3(0.0, 1.0, 0.0)) * _SaturnSun.y < 0.0 ? 1.0 : .56;
                    float3 ice = lerp(float3(.39, .48, .65), float3(.91, .78, .62), saturate(bRing + .34));
                    ice *= lerp(.19, faceLight + forward * .36, light);
                    float opacity = saturate(density * unresolved * (1.0 + .35 * forward));
                    color = lerp(color, ice, opacity);
                }
                return fixed4(color, 1.0);
            }
            ENDCG
        }
    }
}
