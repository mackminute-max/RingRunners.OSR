Shader "BurnWindow/VesperConcrete"
{
    Properties
    {
        _Base ("Concrete color", Color) = (.18,.22,.28,1)
        _Spacing ("Panel spacing", Float) = 7
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface Surf Standard fullforwardshadows
        #pragma target 3.0
        fixed4 _Base;
        float _Spacing;
        struct Input { float3 worldPos; };
        float Hash(float2 p)
        {
            p = frac(p * float2(.1031,.11369));
            p += dot(p,p.yx + 33.33);
            return frac((p.x+p.y)*p.x);
        }
        void Surf(Input input, inout SurfaceOutputStandard output)
        {
            float2 p = (input.worldPos.xz + input.worldPos.y * float2(.23,.42)) / _Spacing;
            float2 tiles = frac(p);
            float2 edgeDistance = min(tiles, 1-tiles);
            float seam = smoothstep(.012, .028 + max(fwidth(p.x),fwidth(p.y))*.36,min(edgeDistance.x,edgeDistance.y));
            // Grain and seams smaller than a pixel only sparkle, so they fade to their average with distance.
            float2 fine = input.worldPos.xz * 15 + input.worldPos.y * 8;
            float grain = lerp(Hash(floor(fine)), .5, saturate(max(fwidth(fine.x), fwidth(fine.y)) - .35));
            seam = lerp(seam, .96, saturate(max(fwidth(p.x), fwidth(p.y)) * 14 - .2));
            float panel = Hash(floor(p));
            float3 concrete = _Base.rgb * (.80 + .24 * panel + .08 * grain);
            output.Albedo = concrete * lerp(.56, 1.0, seam);
            output.Smoothness = .25 + panel * .13;
            output.Metallic = .07;
            output.Occlusion = .91;
            output.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
