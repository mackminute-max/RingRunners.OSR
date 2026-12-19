// Layers of low ground fog (Dunehammer): soft translucent sheets stacked a little apart, drifting noise, faded where
// they meet the ground (camera depth) and near the camera so their edges never show.
Shader "BurnWindow/GroundFog"
{
    Properties
    {
        _Color ("Fog colour", Color) = (.8, .52, .32, .12)
        _Noise ("Noise", 2D) = "gray" {}
        _Drift ("Drift xy, scale", Vector) = (.6, .25, 90, 0)
    }
    SubShader
    {
        Tags { "Queue" = "Transparent-10" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            fixed4 _Color;
            sampler2D _Noise;
            float4 _Drift;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                float4 screen : TEXCOORD1;
                UNITY_FOG_COORDS(2)
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.screen = ComputeScreenPos(o.pos);
                COMPUTE_EYEDEPTH(o.screen.z);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 uv = i.world.xz / _Drift.z + _Time.y * _Drift.xy * .01;
                float n = tex2D(_Noise, uv).r * .65 + tex2D(_Noise, uv * 2.7 + .31).g * .35;
                float scene = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.screen)));
                float soft = saturate((scene - i.screen.z) / 4.0);
                float nearFade = saturate((i.screen.z - 6.0) / 30.0);
                fixed4 c = _Color;
                c.a *= smoothstep(.25, .75, n) * soft * nearFade;
                UNITY_APPLY_FOG(i.fogCoord, c);
                return c;
            }
            ENDCG
        }
    }
}
