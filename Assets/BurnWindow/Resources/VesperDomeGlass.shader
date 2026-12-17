Shader "BurnWindow/VesperDomeGlass"
{
    SubShader
    {
        Tags { "Queue"="Transparent-20" "RenderType"="Transparent" }
        Blend One One
        Cull Off
        ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"
            struct Varying { float4 position : SV_POSITION; float3 world : TEXCOORD0; };
            Varying Vert(appdata_base input)
            {
                Varying output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.world = mul(unity_ObjectToWorld,input.vertex).xyz;
                return output;
            }
            fixed4 Frag(Varying input) : SV_Target
            {
                float3 shape = input.world / float3(2360,1060,2360);
                float3 normal = normalize(shape / float3(1,.449,1));
                float3 view = normalize(_WorldSpaceCameraPos.xyz - input.world);
                float edge = pow(1 - saturate(abs(dot(view, normal))), 2.2);
                float horizon = pow(1 - saturate(input.world.y / 820), 4);
                return float4(float3(.025,.052,.104) * (.13 + .52 * edge + .38 * horizon), 0);
            }
            ENDCG
        }
    }
}
