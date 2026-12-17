Shader "BurnWindow/SaturnIce"
{
    Properties
    {
        _Color ("Ice", Color) = (1,1,1,1)
        _Drift ("Local shear", Float) = 0
        _EclipseReadability ("Shadow debris fill", Range(0,1)) = 0
        _DebrisFinish ("Collision ice finish", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "SaturnLighting.cginc"

            fixed4 _Color;
            float _Drift;
            float _SceneryTime;
            float _EclipseReadability;
            float _DebrisFinish;

            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float3 local : TEXCOORD2;
            };

            Varyings Vert(appdata_base input)
            {
                Varyings output;
                output.world = SaturnLocalDrift(mul(unity_ObjectToWorld, input.vertex).xyz, _SceneryTime * _Drift);
                output.position = UnityWorldToClipPos(output.world);
                output.normal = UnityObjectToWorldNormal(input.normal);
                output.local = input.vertex.xyz;
                return output;
            }

            float Hash(float3 p)
            {
                p = frac(p * .1031);
                p += dot(p, p.yzx + 33.33);
                return frac((p.x + p.y) * p.z);
            }

            float Noise(float3 p)
            {
                float3 i = floor(p);
                float3 t = frac(p);
                t = t * t * (3.0 - 2.0 * t);
                float n0 = lerp(Hash(i), Hash(i + float3(1, 0, 0)), t.x);
                float n1 = lerp(Hash(i + float3(0, 1, 0)), Hash(i + float3(1, 1, 0)), t.x);
                float n2 = lerp(Hash(i + float3(0, 0, 1)), Hash(i + float3(1, 0, 1)), t.x);
                float n3 = lerp(Hash(i + float3(0, 1, 1)), Hash(i + float3(1, 1, 1)), t.x);
                return lerp(lerp(n0, n1, t.y), lerp(n2, n3, t.y), t.z);
            }

            float3 DetailedNormal(float3 world, float3 normal, float height)
            {
                float3 dx = ddx(world);
                float3 dy = ddy(world);
                float3 tx = cross(dy, normal);
                float3 ty = cross(normal, dx);
                float det = dot(dx, tx);
                float3 gradient = (tx * ddx(height) + ty * ddy(height)) * sign(det);
                return normalize(normal * max(abs(det), 1e-6) - gradient);
            }

            fixed4 Frag(Varyings input) : SV_Target
            {
                float3 normal = normalize(input.normal);
                float3 toEye = normalize(_WorldSpaceCameraPos - input.world);
                float3 fromSaturn = input.world * _SaturnScale - _SaturnCenter;
                float sunlight = SaturnSunlight(fromSaturn);
                float3 p = input.local;
                float footprint = length(fwidth(p));
                float medium = 1.0 - smoothstep(.28, 1.1, footprint);
                float fine = 1.0 - smoothstep(.08, .36, footprint);

                float cloudy = Noise(p * .57 + 13.2);
                float granular = Noise(p * 2.25 + cloudy * .62);
                float pore = smoothstep(.57, .78, Noise(p * 6.2 + 4.1));
                float fracturePhase = (p.y * .83 + p.x * .38 - p.z * .46 + (cloudy - .5) * .47) * 6.2831853;
                float fracture = smoothstep(.83, .97, sin(fracturePhase)) * (1.0 - smoothstep(.50, 2.7, fwidth(fracturePhase)));
                fracture *= smoothstep(.39, .65, cloudy);
                float rime = smoothstep(.29, .71, .68 * cloudy + .32 * granular);
                float height = medium * (.055 * granular - .051 * fracture) - .020 * fine * pore;
                float3 textureNormal = DetailedNormal(input.world, normal, height);

                float direct = smoothstep(-.07, .74, dot(textureNormal, _SaturnSun)) * sunlight;
                float reflected = saturate(dot(textureNormal, -normalize(fromSaturn)));
                float edge = pow(1.0 - saturate(dot(normal, toEye)), 2.5);
                float eclipse = (1.0 - sunlight) * _EclipseReadability;
                float3 fill = eclipse * (float3(.20, .25, .34) * (.50 + .50 * reflected) +
                    edge * float3(.16, .20, .27));
                float3 ambient = float3(.18, .22, .32) + reflected * float3(.18, .14, .105);
                float glint = pow(saturate(dot(textureNormal, normalize(_SaturnSun + toEye))), 18.0);
                float sparkle = glint * sunlight * (.025 + .10 * (1.0 - rime) * medium);
                float material = .86 + .19 * cloudy + medium * (.20 * rime - .14 * fracture) - .13 * pore * fine;
                float3 ice = _Color.rgb * material + rime * medium * float3(.037, .051, .067);
                float strata = smoothstep(.38, .71, cloudy + granular * .26);
                ice *= lerp(1.0, .79 + .25 * strata, _DebrisFinish);
                float3 scarp = _DebrisFinish * fracture * medium * float3(.062, .043, .026);
                float3 rim = _DebrisFinish * (edge * (.15 + .11 * eclipse) + .042 * strata) * float3(1.0, .57, .26);
                float3 light = direct * float3(.95, .88, .72) + ambient + edge * .045 + fill;
                return fixed4(ice * light + scarp + rim + sparkle * float3(.95, .98, 1.0), 1.0);
            }
            ENDCG
        }
    }
}
