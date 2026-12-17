Shader "BurnWindow/TitanGateGlow"
{
    SubShader
    {
        Tags { "Queue"="Transparent+9" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZWrite Off
        Blend One One

        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_FOG_COORDS(1)
            };

            Varyings Vert(appdata_base input)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.uv = input.texcoord;
                UNITY_TRANSFER_FOG(output, output.position);
                return output;
            }

            fixed4 Frag(Varyings input) : SV_Target
            {
                float2 edge = abs(input.uv * 2.0 - 1.0);
                float taper = 1.0 - smoothstep(0.54, 1.0, edge.x);
                float fade = 1.0 - smoothstep(0.48, 1.0, edge.y);
                float brightness = (0.32 * exp(-edge.y * edge.y * 12.0) +
                                    0.12 * exp(-edge.y * edge.y * 3.1)) * taper * fade;
                fixed4 glow = fixed4(float3(0.15, 0.72, 1.0) * brightness, 0.0);
                UNITY_APPLY_FOG_COLOR(input.fogCoord, glow, fixed4(0, 0, 0, 0));
                return glow;
            }
            ENDCG
        }
    }
}
