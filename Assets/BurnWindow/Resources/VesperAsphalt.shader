Shader "BurnWindow/VesperAsphalt"
{
    Properties
    {
        _Base ("Asphalt", Color) = (.073,.092,.127,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface Surf Standard fullforwardshadows
        #pragma target 3.0

        fixed4 _Base;
        struct Input { float3 worldPos; };

        float Hash(float2 p)
        {
            p = frac(p * float2(.1031,.11369));
            p += dot(p, p.yx + 33.33);
            return frac((p.x + p.y) * p.x);
        }

        float Noise(float2 p)
        {
            float2 a = floor(p);
            float2 f = frac(p);
            f = f*f*(3-2*f);
            return lerp(lerp(Hash(a), Hash(a+float2(1,0)), f.x),
                lerp(Hash(a+float2(0,1)), Hash(a+1), f.x), f.y);
        }

        void Surf(Input input, inout SurfaceOutputStandard output)
        {
            float2 p = input.worldPos.xz;
            // Fine grain smaller than a pixel only sparkles, so it fades to its average with distance.
            float footprint = max(fwidth(p.x), fwidth(p.y));
            float detail = lerp(Noise(p * 2.4), .5, saturate(footprint * 4 - .25));
            float wear = Noise(p * .087);
            float sheen = smoothstep(.48,.78,Noise(p * float2(.12,.39)));
            output.Albedo = _Base.rgb * (.79 + detail * .19 + wear * .28 - sheen * .14);
            output.Smoothness = .32 + sheen * .30;
            output.Metallic = .16;
            output.Occlusion = .89;
            output.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
