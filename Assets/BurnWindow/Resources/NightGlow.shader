// Light spill for night racing. UV runs -1..1 from the middle of the light; _Billboard turns it to the camera.
Shader "BurnWindow/NightGlow"
{
    Properties
    {
        _Color ("Light", Color) = (1,1,1,1)
        _Billboard ("Face the camera", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "IgnoreProjector"="True" "DisableBatching"="True" }
        Blend One One
        Cull Off
        ZWrite Off
        Offset -2, -2
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            fixed4 _Color;
            float _Billboard;
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; UNITY_FOG_COORDS(1) };
            Varyings Vert(appdata_base v)
            {
                Varyings o;
                if (_Billboard > .5)
                {
                    float3 centre = UnityObjectToViewPos(float3(0, 0, 0));
                    float size = length(mul((float3x3)unity_ObjectToWorld, float3(1, 0, 0)));
                    o.position = mul(UNITY_MATRIX_P, float4(centre + float3(v.texcoord.xy * size * .5, 0), 1));
                }
                else
                    o.position = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                UNITY_TRANSFER_FOG(o, o.position);
                return o;
            }
            fixed4 Frag(Varyings i) : SV_Target
            {
                float falloff = saturate(1 - length(i.uv));
                fixed4 colour = fixed4(_Color.rgb * falloff * falloff, 0);
                UNITY_APPLY_FOG_COLOR(i.fogCoord, colour, fixed4(0, 0, 0, 0));
                return colour;
            }
            ENDCG
        }
    }
}
