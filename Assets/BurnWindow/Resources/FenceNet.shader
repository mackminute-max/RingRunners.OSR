// The catch fence's diamond wire, drawn as a filtered pattern: thin wire geometry shimmers badly at speed.
// UV is in metres across the panel.
Shader "BurnWindow/FenceNet"
{
    Properties { _Color ("Wire", Color) = (.2,.21,.23,1) }
    SubShader
    {
        Tags { "Queue"="Transparent-10" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma target 3.0
            #include "UnityCG.cginc"
            fixed4 _Color;
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; UNITY_FOG_COORDS(1) };
            Varyings Vert(appdata_base v)
            {
                Varyings o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                UNITY_TRANSFER_FOG(o, o.position);
                return o;
            }
            float Wire(float t)
            {
                const float width = .07;
                float blur = max(fwidth(t), 1e-4);
                float sharp = saturate((width * .5 + blur * .5 - abs(frac(t) - .5)) / blur) * saturate(width / blur + .5);
                // Too fine to resolve: settle to the even tone the wires average out to.
                return lerp(sharp, width, saturate(blur * 3 - .5));
            }
            fixed4 Frag(Varyings i) : SV_Target
            {
                float a = Wire((i.uv.y + i.uv.x) / .146), b = Wire((i.uv.y - i.uv.x) / .146);
                fixed4 colour = _Color;
                UNITY_APPLY_FOG(i.fogCoord, colour);
                colour.a = 1 - (1 - a) * (1 - b);
                return colour;
            }
            ENDCG
        }
    }
}
