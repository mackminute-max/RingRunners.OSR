Shader "BurnWindow/TitanAir"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            struct Vertex
            {
                float4 position : POSITION;
                float2 uv : TEXCOORD0;
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                fixed4 color : COLOR;
            };

            Varyings Vert(Vertex input)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(input.position);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }

            fixed4 Frag(Varyings input) : SV_Target
            {
                float2 center = input.uv * 2.0 - 1.0;
                float feather = saturate(1.0 - dot(center, center));
                float grain = 0.76 + 0.24 * sin(input.uv.x * 17.0 + input.uv.y * 4.0) *
                    sin(input.uv.y * 9.0 - input.uv.x * 5.0);
                return fixed4(input.color.rgb, input.color.a * feather * feather * grain);
            }
            ENDCG
        }
    }
}
