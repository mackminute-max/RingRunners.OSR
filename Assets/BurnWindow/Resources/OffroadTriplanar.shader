// Offroad kit geology and drivable faces (rocks, cliffs, ice slabs, ramp tops): the terrain's own ground textures
// projected from three sides in world space, so models need no UVs and match the ground they stand in, with a
// lighter dust/frost tint on faces that look up.
Shader "BurnWindow/OffroadTriplanar"
{
    Properties
    {
        _Albedo ("Albedo (height in A)", 2D) = "white" {}
        _Detail ("Detail (normal RG, smoothness B, occlusion A)", 2D) = "bump" {}
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _TopTint ("Upward face tint", Color) = (1.1, 1.05, 1, 1)
        _Tiling ("Metres per tile", Float) = 6
        _TopAmount ("Upward tint amount", Range(0, 1)) = .5
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows addshadow
        #pragma target 3.5
        #pragma multi_compile_instancing

        sampler2D _Albedo, _Detail;
        fixed4 _Tint, _TopTint;
        float _Tiling, _TopAmount;

        struct Input
        {
            float3 worldPos;
            float3 worldNormal;
            INTERNAL_DATA
        };

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float3 n = WorldNormalVector(IN, float3(0, 0, 1));
            float3 w = pow(abs(n), 4);
            w /= dot(w, 1);
            float3 p = IN.worldPos / _Tiling;
            float4 ax = tex2D(_Albedo, p.zy), ay = tex2D(_Albedo, p.xz), az = tex2D(_Albedo, p.xy);
            float4 dx = tex2D(_Detail, p.zy), dy = tex2D(_Detail, p.xz), dz = tex2D(_Detail, p.xy);
            float4 a = ax * w.x + ay * w.y + az * w.z;
            float4 d = dx * w.x + dy * w.y + dz * w.z;
            float up = saturate(n.y * 1.6 - .5) * _TopAmount;
            o.Albedo = a.rgb * _Tint.rgb * lerp(1, _TopTint.rgb, up);
            // The packed normals are tangent-space for a flat projection; used gently they still break up the faces.
            o.Normal = normalize(float3((d.rg * 2 - 1) * .6, 1));
            o.Smoothness = d.b;
            o.Occlusion = d.a;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
