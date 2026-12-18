// A glowing road line that never gets thinner than about two pixels, so it does not crawl in the distance.
// TEXCOORD0 holds each vertex's offset from the middle of the line.
Shader "BurnWindow/LitLine"
{
    Properties { _Color ("Colour", Color) = (1,1,1,1) }
    SubShader
    {
        Tags { "Queue"="Geometry+10" "RenderType"="Opaque" }
        Cull Off
        Offset -1, -1
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            fixed4 _Color;
            struct Input { float4 vertex : POSITION; float3 across : TEXCOORD0; };
            struct Varyings { float4 position : SV_POSITION; UNITY_FOG_COORDS(0) };
            Varyings Vert(Input v)
            {
                Varyings o;
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                float pixel = distance(world, _WorldSpaceCameraPos) * 2 / (abs(unity_CameraProjection._m11) * _ScreenParams.y);
                float half_width = max(length(v.across), 1e-4);
                world += v.across * (max(1, pixel / half_width) - 1);
                o.position = mul(UNITY_MATRIX_VP, float4(world, 1));
                UNITY_TRANSFER_FOG(o, o.position);
                return o;
            }
            fixed4 Frag(Varyings i) : SV_Target
            {
                fixed4 colour = _Color;
                UNITY_APPLY_FOG(i.fogCoord, colour);
                return colour;
            }
            ENDCG
        }
    }
}
