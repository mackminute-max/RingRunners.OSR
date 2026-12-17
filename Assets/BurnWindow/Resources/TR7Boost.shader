Shader "BurnWindow/TR7Boost"
{
    Properties
    {
        _Power ("Boost Response", Range(0,1)) = 0
        _Core ("White-Hot Core", Range(0,1)) = 0
    }

    SubShader
    {
        Tags { "Queue"="Transparent+15" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            float _Power;
            float _Core;

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normal : TEXCOORD1;
                float3 world : TEXCOORD2;
            };

            Varyings Vert(appdata_base input)
            {
                float4 position = input.vertex;
                float age = input.texcoord.y;
                float phase = _Time.y * 27.0 + age * 16.0;
                position.xy *= 1.0 + sin(phase) * age * 0.13;
                position.x += sin(phase * 0.57) * age * age * 0.16;
                position.y += cos(phase * 0.83) * age * age * 0.12;
                Varyings output;
                output.position = UnityObjectToClipPos(position);
                output.uv = input.texcoord;
                output.normal = UnityObjectToWorldNormal(input.normal);
                output.world = mul(unity_ObjectToWorld, position).xyz;
                return output;
            }

            fixed4 Frag(Varyings input) : SV_Target
            {
                float along = input.uv.y;
                float3 normal = normalize(input.normal);
                float3 view = normalize(_WorldSpaceCameraPos - input.world);
                float surface = abs(dot(normal, view));
                float flareKnots = 0.78 + 0.22 * smoothstep(-0.35, 0.55,
                    cos(along * (21.0 + _Core * 5.0) - _Time.y * 34.0));
                float fade = 1.0 - smoothstep(0.31 + _Core * 0.16, 1.0, along);
                float edge = smoothstep(0.04, 0.73, surface);
                float3 hot = lerp(float3(0.20, 0.82, 1.0), float3(0.93, 1.0, 0.94), _Core);
                float3 cool = lerp(float3(0.23, 0.53, 1.0), float3(0.32, 0.87, 1.0), _Core);
                float3 color = lerp(hot, cool, smoothstep(0.20, 0.87, along));
                float alpha = _Power * fade * flareKnots * lerp(0.42, 0.62, _Core) * lerp(edge, 1.0, _Core * 0.82);
                return fixed4(color * alpha, alpha);
            }
            ENDCG
        }
    }
}
