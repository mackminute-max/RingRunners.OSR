// Tyre tracks on Dunehammer (OffroadEffects): tread strips tinted per surface by vertex colour, fading out over
// _FadeSeconds from the time in TEXCOORD1.x that each segment was laid. Drawn just over the ground.
Shader "BurnWindow/OffroadTrack"
{
    Properties
    {
        _MainTex ("Tread", 2D) = "white" {}
        _FadeSeconds ("Fade seconds", Float) = 60
    }
    SubShader
    {
        Tags { "Queue" = "Geometry+50" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Offset -2, -2
        Pass
        {
            Tags { "LightMode" = "ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            #include "Lighting.cginc"

            sampler2D _MainTex;
            float _FadeSeconds;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; float2 birth : TEXCOORD1; fixed4 color : COLOR; float3 normal : NORMAL; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; float age : TEXCOORD1; UNITY_FOG_COORDS(2) };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                o.age = (_Time.y - v.birth.x) / _FadeSeconds;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 tread = tex2D(_MainTex, i.uv);
                fixed4 c = i.color;
                // Lit roughly like the ground: ambient plus the sun from above.
                float light = saturate(_LightColor0.a > 0 ? .55 + .45 * saturate(_WorldSpaceLightPos0.y) : .6);
                c.rgb *= tread.rgb * (UNITY_LIGHTMODEL_AMBIENT.rgb + _LightColor0.rgb * light * .7);
                c.a *= tread.a * saturate(1 - i.age) * step(0, i.age);
                UNITY_APPLY_FOG(i.fogCoord, c);
                return c;
            }
            ENDCG
        }
    }
}
