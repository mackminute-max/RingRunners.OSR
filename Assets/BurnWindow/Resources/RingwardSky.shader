Shader "BurnWindow/RingwardSky"
{
    // Amber Titan haze over the Ringward Dome with a large ringed Saturn hanging above the far turn.
    Properties
    {
        _Zenith ("Zenith", Color) = (.40,.25,.22,1)
        _Horizon ("Horizon", Color) = (.94,.60,.36,1)
        _Below ("Below horizon", Color) = (.46,.32,.25,1)
        _SaturnDir ("Saturn direction", Vector) = (-.33,.43,1,0)
        _SaturnSize ("Saturn angular radius", Float) = .2
        _RingNormal ("Ring plane normal", Vector) = (.22,1,-.38,0)
        _SunDir ("Sun direction", Vector) = (.62,.36,.44,0)
        _Night ("Night", Float) = 0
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
            #pragma target 3.0
            #include "UnityCG.cginc"

            fixed4 _Zenith, _Horizon, _Below;
            float4 _SaturnDir, _RingNormal, _SunDir;
            float _SaturnSize, _Night;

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
                float2 a = floor(p);
                float2 f = frac(p);
                f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(a), Hash(a + float2(1, 0)), f.x), lerp(Hash(a + float2(0, 1)), Hash(a + 1), f.x), f.y);
            }

            float Fbm(float2 p)
            {
                float sum = 0, amp = .5;
                for (int i = 0; i < 5; i++) { sum += Noise(p) * amp; p = p * 2.03 + 7.1; amp *= .5; }
                return sum;
            }

            float Band(float r, float a, float b, float w) { return smoothstep(a - w, a + w, r) * (1 - smoothstep(b - w, b + w, r)); }

            fixed4 Frag(Varyings input) : SV_Target
            {
                float3 ray = normalize(input.direction);
                float3 sun = normalize(_SunDir.xyz);
                float h = ray.y;
                float3 sky = lerp(_Horizon.rgb, _Zenith.rgb, pow(saturate(h), .55));
                sky = lerp(sky, _Below.rgb, saturate(-h * 5));
                sky += float3(1, .62, .32) * pow(saturate(dot(ray, sun)), 24) * .45;

                // Long streaky haze clouds.
                float2 cloudUv = ray.xz / (abs(h) + .18) * float2(1.1, 2.6);
                float cloud = smoothstep(.45, .78, Fbm(cloudUv * 1.7)) * saturate(h * 4) * (1 - saturate(h * 1.4));
                sky = lerp(sky, float3(.98, .70, .46), cloud * .42);
                if (_Night > .5)
                {
                    // A black sky with stars, falling to an amber haze along the horizon.
                    float glow = pow(1 - saturate(h * 2.6), 3);
                    sky = lerp(float3(.012, .011, .022), float3(.50, .26, .09), glow);
                    sky = lerp(sky, float3(.10, .06, .035), saturate(-h * 6));
                    float3 cell = floor(ray * 260);
                    float pick = Hash(cell.xy + cell.z * 17.7);
                    float spot = 1 - saturate(length(frac(ray * 260) - .5) * 2.4);
                    sky += step(.985, pick) * spot * saturate(h * 5) * (.4 + .9 * frac(pick * 977));
                    sky += float3(.30, .17, .08) * cloud * .12;
                }

                float3 centre = normalize(_SaturnDir.xyz);
                float3 normal = normalize(_RingNormal.xyz);
                float radius = sin(_SaturnSize);
                float b = dot(ray, centre);
                float disc = b * b - (1 - radius * radius);
                float planetT = 1e4;
                float3 color = sky;
                float coverage = 0;
                if (disc > 0 && b > 0)
                {
                    planetT = b - sqrt(disc);
                    float3 n = normalize(ray * planetT - centre);
                    float latitude = dot(n, normal);
                    float3 east = normalize(cross(normal, float3(0, 0, 1)));
                    float longitude = atan2(dot(n, cross(normal, east)), dot(n, east));
                    float2 swirl = float2(longitude * 5.0, latitude * 22.0);
                    float flow = (Fbm(swirl + Fbm(swirl * 1.7) * 2.2) - .5) * 2.4;
                    float belts = smoothstep(-.4, .5, sin(latitude * 38 + flow * 1.3) * .6 + .4 * sin(latitude * 91 + flow));
                    float3 clouds = lerp(float3(.70, .46, .28), float3(.98, .86, .66), belts);
                    clouds = lerp(clouds, float3(.64, .62, .62), smoothstep(.7, .95, abs(latitude)) * .6);
                    // Saturn is lit from the left, so its day side and terminator both show.
                    float3 starlight = normalize(float3(-.86, .30, -.40));
                    float light = pow(saturate(dot(n, starlight) * .9 + .1), .7);
                    color = clouds * (.09 + 1.05 * light);
                    coverage = smoothstep(0, .004, disc);
                }

                float ringT = dot(centre, normal) / dot(ray, normal);
                if (ringT > 0 && ringT < planetT)
                {
                    float r = length(ray * ringT - centre) / radius / .7;
                    float w = max(.004, fwidth(r));
                    float density = .25 * Band(r, 1.24, 1.53, w) + .75 * Band(r, 1.53, 1.95, w) +
                        .55 * Band(r, 2.03, 2.27, w) + .35 * Band(r, 2.31, 2.33, w);
                    // Fine ringlets, filtered so they do not shimmer.
                    density *= .80 + .14 * sin(r * 55) * saturate(1.5 - fwidth(r * 55)) +
                        .10 * sin(r * 173) * saturate(1.5 - fwidth(r * 173));
                    float3 ice = lerp(float3(1.02, .84, .62), float3(1.18, 1.05, .86), Band(r, 1.53, 1.95, w));
                    color = lerp(color, ice * (.65 + .35 * saturate(dot(normal, sun) + .6)), saturate(density) * .96);
                    coverage = max(coverage, saturate(density) * .96);
                }

                // Seen through Titan's haze: the planet is softened toward the sky colour near the horizon.
                float haze = .10 + .55 * pow(1 - saturate(h * 3), 2);
                haze = lerp(haze, haze * .8, _Night);
                color = lerp(sky, lerp(color, sky, haze), coverage);
                return fixed4(color, 1);
            }
            ENDCG
        }
    }
}
