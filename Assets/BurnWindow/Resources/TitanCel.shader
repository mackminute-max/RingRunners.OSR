Shader "BurnWindow/TitanCel"
{
    Properties
    {
        _MainTex ("Surface", 2D) = "white" {}
        _Color ("Base Color", Color) = (1,1,1,1)
        _Glossiness ("Ink Highlight", Range(0,1)) = 0.12
        _WhiteStencil ("White decal stencil", Float) = 0
        _DarkStencil ("Dark decal stencil", Float) = 0
        _CargoStripe ("Cargo stripe", Float) = 0
        _CargoColor ("Cargo livery color", Color) = (1,1,1,1)
        _EmissionColor ("Lamp Color", Color) = (0,0,0,1)
        _SaturnSpace ("Orbital illumination", Float) = 0
        _EclipseReadability ("Shadow debris fill", Range(0,1)) = 0
    }

    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            #include "SaturnLighting.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _Color;
            fixed4 _EmissionColor;
            float _Glossiness;
            float _WhiteStencil;
            float _DarkStencil;
            float _CargoStripe;
            fixed4 _CargoColor;
            float _SaturnSpace;
            float _EclipseReadability;

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float3 world : TEXCOORD2;
                UNITY_FOG_COORDS(3)
            };

            Varyings Vert(appdata_base input)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.uv = TRANSFORM_TEX(input.texcoord, _MainTex);
                output.normal = UnityObjectToWorldNormal(input.normal);
                output.world = mul(unity_ObjectToWorld, input.vertex).xyz;
                UNITY_TRANSFER_FOG(output, output.position);
                return output;
            }

            fixed4 Frag(Varyings input) : SV_Target
            {
                float3 normal = normalize(input.normal);
                float3 view = normalize(_WorldSpaceCameraPos - input.world);
                float3 keyLight = normalize(float3(-0.62, 0.65, -0.53));
                if (_SaturnSpace > .5)
                    keyLight = _SaturnSun;
                float3 fill = normalize(float3(0.37, 0.76, 0.47));
                float daylight = dot(normal, keyLight);
                float midtone = smoothstep(0.09, 0.18, daylight);
                float lit = smoothstep(0.59, 0.69, daylight);
                float3 lightColor = lerp(float3(0.59, 0.64, 0.77), float3(0.85, 0.80, 0.74), midtone);
                lightColor = lerp(lightColor, float3(1.05, 0.99, 0.88), lit);
                lightColor *= lerp(0.83, 1.0, smoothstep(0.08, 0.28, dot(normal, view)));

                float specular = smoothstep(0.92, 0.957, dot(normal, normalize(keyLight + view)));
                float broadReflection = smoothstep(0.67, 0.81, dot(normal, normalize(fill + view)));
                float highlight = specular * _Glossiness * (0.14 + lit * 0.33);
                highlight += broadReflection * _Glossiness * _Glossiness * 0.19;

                fixed3 texel = tex2D(_MainTex, input.uv).rgb;
                if (_WhiteStencil > .5)
                    clip(min(texel.r, min(texel.g, texel.b)) - .48);
                if (_DarkStencil > .5)
                    clip(.43 - max(texel.r, max(texel.g, texel.b)));
                fixed3 paint = _Color.rgb;
                if (_CargoStripe > .5)
                {
                    float distanceToStripe = abs(input.uv.x - lerp(.82, .49, input.uv.y));
                    float stripe = 1 - smoothstep(.075, .079, distanceToStripe);
                    paint = lerp(paint, _CargoColor.rgb, stripe);
                }
                fixed3 baseColor = texel * paint;
                if (_SaturnSpace > .5)
                {
                    float sunlight = SaturnSunlight(input.world * _SaturnScale - _SaturnCenter);
                    lightColor *= lerp(float3(.56, .61, .72), float3(1.0, 1.0, 1.0), sunlight);
                    float eclipse = (1.0 - sunlight) * _EclipseReadability;
                    float3 fromSaturn = input.world * _SaturnScale - _SaturnCenter;
                    float bounce = .32 + .68 * saturate(dot(normal, normalize(-fromSaturn)));
                    float edge = pow(1.0 - saturate(dot(normal, view)), 2.4);
                    lightColor += eclipse * (bounce * float3(.30, .37, .49) + edge * float3(.18, .22, .30));
                    highlight *= sunlight;
                }
                fixed4 output = fixed4(baseColor * lightColor + highlight * fixed3(0.97, 0.92, 0.79) + _EmissionColor.rgb, 1.0);
                UNITY_APPLY_FOG(input.fogCoord, output);
                return output;
            }
            ENDCG
        }
    }
}
