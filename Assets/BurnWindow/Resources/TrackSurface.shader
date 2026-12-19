// Paved Ground circuits (RoadSurface.cs): procedural asphalt grain under the baked surface map.
// _Map, in road space (U across the road, V along it): R laid rubber, G asphalt age (0 old and grey, 1 new and dark),
// B skid marks, A crack density. _Width and _Along turn the UVs back into metres for the fine detail.
Shader "BurnWindow/TrackSurface"
{
    Properties
    {
        _Base ("Asphalt", Color) = (.105,.108,.115,1)
        _Map ("Surface map", 2D) = "black" {}
        _Width ("Road width (m)", Float) = 16
        _Along ("Map length (m)", Float) = 1000
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface Surf Standard fullforwardshadows
        #pragma target 3.5

        fixed4 _Base;
        sampler2D _Map;
        float _Width, _Along;
        struct Input { float3 worldPos; float2 uv_Map; };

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

        // Thin wandering lines where a noise field crosses its middle value.
        float Cracks(float2 p, float footprint)
        {
            float n = Noise(p) * .65 + Noise(p * 2.3 + 7.1) * .35;
            float w = .012 + footprint * .35;
            return 1 - smoothstep(0, w, abs(n - .5));
        }

        void Surf(Input input, inout SurfaceOutputStandard output)
        {
            float4 m = tex2D(_Map, input.uv_Map);
            float rubber = m.r, age = m.g, skids = m.b, crackDensity = m.a;
            float2 p = input.worldPos.xz;
            // Road space in metres: across and along.
            float2 r = float2(input.uv_Map.x * _Width, input.uv_Map.y * _Along);
            float footprint = max(fwidth(p.x), fwidth(p.y));
            float far = saturate(footprint * 4 - .25);

            // Aggregate grain, fading to its average where it would only sparkle.
            float detail = lerp(Noise(p * 2.4), .5, far);
            // Exposed stones: pale specks a few centimetres across, gone to their average in the distance.
            float stones = lerp(smoothstep(.72, .9, Noise(p * 9.0)) * .6 + Noise(p * 23.0) * .4, .25, saturate(footprint * 12 - .2));
            float coarse = Noise(p * .087);
            float sheen = smoothstep(.48,.78,Noise(p * float2(.12,.39)));
            float3 albedo = _Base.rgb * (.74 + detail * .22 + stones * .32 + coarse * .28 - sheen * .1);
            float smooth = .16 + sheen * .12;

            // Asphalt age: new blocks darker and tighter, old ones bleached grey with exposed stone.
            float3 aged = lerp(albedo * 1.22 + float3(.012,.011,.010), albedo * .86, age);
            albedo = aged;
            smooth -= (1 - age) * .06;

            // Laid rubber: two dark tyre lanes, streaked along the direction of travel, slightly polished.
            float streak = lerp(Noise(float2(r.x * 3.5, r.y * .06)), .5, far);
            float laid = saturate(rubber * (.75 + streak * .5));
            albedo *= lerp(1, .3, laid);
            smooth += laid * .12;

            // Skid marks in the braking zones: long dark stripes in pairs.
            float stripes = smoothstep(.58, .78, lerp(Noise(float2(r.x * 6.0, r.y * .025 + 3.7)), .5, far));
            albedo *= 1 - skids * stripes * .55;

            // Off the line: marbles and dust lighten the surface a little; oil drips darken the middle of the lanes.
            float marbles = (1 - saturate(rubber * 2.5)) * smoothstep(.62, .9, Noise(r * float2(1.6, .7)));
            albedo = lerp(albedo, float3(.17,.16,.15), marbles * .25 * (1 - far * .5));
            float oil = smoothstep(.83, .93, Noise(r * float2(.55, .18) + 11.3)) * (1 - rubber);
            albedo *= 1 - oil * .35;
            smooth += oil * .2;

            // Cracks, sealed with glossy black tar.
            // Sealed cracks: thin tar lines in scattered clusters, mostly off the line and on old asphalt.
            float cluster = smoothstep(.55, .75, Noise(r * float2(.05, .02) + 3.1));
            float crack = Cracks(r * float2(1.7, 1.1), footprint) * cluster * smoothstep(.3, .75, crackDensity) * (1 - far * .8);
            albedo = lerp(albedo, float3(.025,.025,.028), crack * .7);
            smooth = lerp(smooth, .45, crack);

            // Dust gathers at the edges.
            float edge = smoothstep(.82, 1, abs(input.uv_Map.x * 2 - 1));
            albedo = lerp(albedo, albedo * 1.35 + float3(.02,.018,.015), edge * .6);

            output.Albedo = albedo;
            output.Smoothness = saturate(smooth);
            output.Metallic = .02;
            output.Occlusion = .9 - crack * .3;
            output.Alpha = 1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
