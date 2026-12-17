Shader "BurnWindow/OrbitalHazardMarker"
{
    Properties
    {
        _Style ("Opacity and intercept", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent+18" "RenderType"="Transparent" }
        Cull Off
        ZWrite Off
        ZTest LEqual
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            float4 _Style;

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                float visible : TEXCOORD1;
            };

            Varyings Vert(appdata_base input)
            {
                Varyings output;
                float3 world = mul(unity_ObjectToWorld, float4(0.0, 0.0, 0.0, 1.0)).xyz;
                float3 view = mul(UNITY_MATRIX_V, float4(world, 1.0)).xyz;
                float radius = length(mul((float3x3)unity_ObjectToWorld, float3(1.0, 0.0, 0.0)));
                float depth = max(.1, -view.z);
                float pixel = 2.0 * depth / (_ScreenParams.y * UNITY_MATRIX_P._m11);
                float extent = max(radius * 1.42, pixel * 15.0);

                // Move the marker just in front of its debris while retaining the same projected center.
                float push = min(radius * 1.16, depth * .55);
                float perspective = (depth - push) / depth;
                view.xy = (view.xy + input.vertex.xy * extent) * perspective;
                view.z += push;
                output.position = mul(UNITY_MATRIX_P, float4(view, 1.0));
                output.uv = input.texcoord.xy * 2.0 - 1.0;
                output.visible = smoothstep(radius * .85, radius * 2.2, depth);
                return output;
            }

            float RoundedCorner(float2 p, float width, float feather, float arm)
            {
                float horizontal = max(abs(p.y - .87) - width, arm - p.x);
                float vertical = max(abs(p.x - .87) - width, arm - p.y);
                float segment = max(min(horizontal, vertical), max(p.x, p.y) - .87 - width);
                return 1.0 - smoothstep(-feather, feather, segment);
            }

            fixed4 Frag(Varyings input) : SV_Target
            {
                float2 p = abs(input.uv);
                float pixel = max(fwidth(p.x), fwidth(p.y));
                float stroke = max(.012, pixel * lerp(.69, .90, _Style.y));
                float trim = min(.112, stroke + pixel * 1.2 + .014);
                float arm = lerp(.68, .57, _Style.y);
                float keyline = RoundedCorner(p, trim, pixel * .38, arm - pixel);
                float mark = RoundedCorner(p, stroke, pixel * .41, arm);
                float3 amber = lerp(float3(1.0, .69, .29), float3(1.0, .79, .45), _Style.y);
                return fixed4(lerp(float3(.043, .023, .015), amber, mark),
                    keyline * _Style.x * input.visible);
            }
            ENDCG
        }
    }
}
