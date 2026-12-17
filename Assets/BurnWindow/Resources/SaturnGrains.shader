Shader "BurnWindow/SaturnGrains"
{
    Properties
    {
        _IceTint ("Ice tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "SaturnLighting.cginc"

            fixed4 _IceTint;
            float _SceneryTime;
            float _Streamers;

            struct Vertex
            {
                float4 center : POSITION;
                float2 uv : TEXCOORD0;
                float2 detail : TEXCOORD1;
                float3 tangent : TEXCOORD2;
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float shade : TEXCOORD1;
                float alpha : TEXCOORD2;
            };

            Varyings Vert(Vertex input)
            {
                Varyings output;
                float3 world = SaturnLocalDrift(mul(unity_ObjectToWorld, input.center).xyz, _SceneryTime);
                float3 view = mul(UNITY_MATRIX_V, float4(world, 1.0)).xyz;
                float depth = max(0.0, -view.z);
                float pixel = depth * 2.0 / (_ScreenParams.y * UNITY_MATRIX_P._m11);
                float radius = clamp(input.detail.x, .43 * pixel, 3.1 * pixel);
                float3 tangentView = mul((float3x3)UNITY_MATRIX_V, input.tangent);
                float2 projected = tangentView.xy + view.xy * tangentView.z / max(depth, 1.0);
                float projection = length(projected);
                float2 axis = projection > .001 ? projected / projection : float2(1.0, 0.0);
                axis = normalize(lerp(float2(1.0, 0.0), axis, _Streamers) + float2(1e-5, 0.0));
                float2 across = float2(-axis.y, axis.x);
                float aspect = lerp(1.0, 1.85, input.detail.y) + _Streamers * saturate(projection) * (1.3 + 1.3 * input.detail.y);
                float2 offset = input.uv * 2.0 - 1.0;
                view.xy += radius * (axis * offset.x * aspect + across * offset.y);
                output.position = mul(UNITY_MATRIX_P, float4(view, 1.0));
                output.uv = input.uv;
                float sun = SaturnSunlight(world * _SaturnScale - _SaturnCenter);
                float forward = saturate(dot(normalize(world - _WorldSpaceCameraPos), _SaturnSun));
                output.shade = .20 + sun * (.80 + _Streamers * (.29 + .28 * forward * forward));
                float area = saturate(input.detail.x * input.detail.x / (radius * radius));
                float distanceFade = 1.0 - smoothstep(1060.0, 2090.0, depth);
                output.alpha = lerp(.38, .86, input.detail.y) * area * distanceFade * smoothstep(2.5, 12.0, depth);
                return output;
            }

            fixed4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.uv * 2.0 - 1.0;
                float profile = 1.0 - smoothstep(.20, 1.0, dot(p, p));
                float3 ice = lerp(float3(.34, .43, .63), float3(1.0, .92, .76), saturate(input.shade));
                return fixed4(ice * _IceTint.rgb, profile * input.alpha * input.shade);
            }
            ENDCG
        }
    }
}
