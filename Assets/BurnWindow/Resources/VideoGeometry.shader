// Replacement shader for the outline pass: view-space normal, and inverse depth (negative on vehicles).
Shader "Hidden/BurnWindow/VideoGeometry"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            float _OutlineVehicle;

            struct Varyings { float4 position : SV_POSITION; float3 normal : TEXCOORD0; float depth : TEXCOORD1; };

            Varyings Vert(appdata_base v)
            {
                Varyings o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.normal = COMPUTE_VIEW_NORMAL;
                o.depth = -UnityObjectToViewPos(v.vertex).z;
                return o;
            }

            float4 Frag(Varyings i) : SV_Target
            {
                float inverse = 1.0 / max(i.depth, 0.05);
                return float4(normalize(i.normal), _OutlineVehicle > 0.5 ? -inverse : inverse);
            }
            ENDCG
        }
    }
}
