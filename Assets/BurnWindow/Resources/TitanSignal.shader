Shader "BurnWindow/TitanSignal"
{
    Properties
    {
        _Color ("Signal Color", Color) = (0.050, 0.063, 0.076, 1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            fixed4 _Color;
            struct Varyings
            {
                float4 position : SV_POSITION;
                UNITY_FOG_COORDS(0)
            };

            Varyings Vert(appdata_base input)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(input.vertex);
                UNITY_TRANSFER_FOG(output, output.position);
                return output;
            }

            fixed4 Frag(Varyings input) : SV_Target
            {
                fixed4 signal = _Color;
                UNITY_APPLY_FOG(input.fogCoord, signal);
                return signal;
            }
            ENDCG
        }
    }
}
