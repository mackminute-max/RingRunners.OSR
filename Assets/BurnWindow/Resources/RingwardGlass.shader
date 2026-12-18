Shader "BurnWindow/RingwardGlass"
{
    // Faint additive glazing for the Ringward Dome: brighter at grazing angles.
    Properties
    {
        _Tint ("Tint", Color) = (.95,.62,.36,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent-20" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend One One
        Cull Off
        ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"
            fixed4 _Tint;
            struct Varying { float4 position : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; };
            Varying Vert(appdata_base input)
            {
                Varying output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.world = mul(unity_ObjectToWorld, input.vertex).xyz;
                output.normal = UnityObjectToWorldNormal(input.normal);
                return output;
            }
            fixed4 Frag(Varying input) : SV_Target
            {
                float3 view = normalize(_WorldSpaceCameraPos.xyz - input.world);
                float edge = pow(1 - saturate(abs(dot(view, normalize(input.normal)))), 2.4);
                return float4(_Tint.rgb * (.025 + .16 * edge), 0);
            }
            ENDCG
        }
    }
}
