Shader "BurnWindow/TrialGhost"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct Varyings
            {
                float4 position : SV_POSITION;
                float rim : TEXCOORD0;
            };

            Varyings vert(appdata_base vertex)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(vertex.vertex);
                float3 view = normalize(ObjSpaceViewDir(vertex.vertex));
                output.rim = 1.0 - saturate(dot(view, normalize(vertex.normal)));
                return output;
            }

            fixed4 frag(Varyings input) : SV_Target
            {
                return fixed4(0.34, 0.86, 1.0, 0.24 + input.rim * 0.35);
            }
            ENDCG
        }
    }
}
