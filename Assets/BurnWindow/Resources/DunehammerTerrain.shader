// Dunehammer's terrain (DunehammerTerrain.cs): four painted layers (dirt, gravel, ice, slush) blended by their own
// heights so pebbles poke through dirt and frost sits in the cracks, each sampled at two scales mixed by a macro
// noise so nothing tiles; steep ground turns to layered ice bedrock projected from the side; and a wear map darkens
// and packs the racing line as cars run over it.
Shader "BurnWindow/DunehammerTerrain"
{
    Properties
    {
        _Control ("Splat", 2D) = "red" {}
        _A0 ("Dirt", 2D) = "white" {}
        _A1 ("Gravel", 2D) = "white" {}
        _A2 ("Ice", 2D) = "white" {}
        _A3 ("Slush", 2D) = "white" {}
        _D0 ("Dirt detail", 2D) = "bump" {}
        _D1 ("Gravel detail", 2D) = "bump" {}
        _D2 ("Ice detail", 2D) = "bump" {}
        _D3 ("Slush detail", 2D) = "bump" {}
        _RockA ("Rock", 2D) = "white" {}
        _RockD ("Rock detail", 2D) = "bump" {}
        _Macro ("Macro", 2D) = "gray" {}
        _Wear ("Wear", 2D) = "black" {}
        _Tiling ("Metres per tile", Vector) = (5, 3, 8, 5)
        _RockTiling ("Rock metres per tile", Float) = 9
        _TerrainRect ("Terrain origin xz, size xz", Vector) = (-768, -768, 1536, 1536)
        _WearRect ("Wear origin xz, size xz", Vector) = (-500, -500, 1000, 1000)
        _GroundFog ("Ground fog colour", Color) = (.78, .5, .3, 1)
        _GroundFogLevel ("Ground fog top, depth, density", Vector) = (11, 7, .012, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry-100" "TerrainCompatible" = "True" }

        CGPROGRAM
        #pragma surface surf Standard vertex:vert finalcolor:groundfog fullforwardshadows addshadow
        #pragma target 4.0

        // Shared sampler states: the repeating layers all use _A0's, which keeps under the sampler limit.
        sampler2D _Control, _Wear;
        UNITY_DECLARE_TEX2D(_A0);
        UNITY_DECLARE_TEX2D_NOSAMPLER(_A1);
        UNITY_DECLARE_TEX2D_NOSAMPLER(_A2);
        UNITY_DECLARE_TEX2D_NOSAMPLER(_A3);
        UNITY_DECLARE_TEX2D_NOSAMPLER(_D0);
        UNITY_DECLARE_TEX2D_NOSAMPLER(_D1);
        UNITY_DECLARE_TEX2D_NOSAMPLER(_D2);
        UNITY_DECLARE_TEX2D_NOSAMPLER(_D3);
        UNITY_DECLARE_TEX2D_NOSAMPLER(_RockA);
        UNITY_DECLARE_TEX2D_NOSAMPLER(_RockD);
        UNITY_DECLARE_TEX2D_NOSAMPLER(_Macro);
        #define TILE(tex, uv) UNITY_SAMPLE_TEX2D_SAMPLER(tex, _A0, uv)
        float4 _Tiling, _TerrainRect, _WearRect;
        float _RockTiling;
        float4 _GroundFog, _GroundFogLevel;

        struct Input
        {
            float3 worldPos;
            float3 flatNormal;
        };

        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            // Terrain meshes carry no tangents: u along world x, v along world z, as Unity's own terrain shaders do.
            v.tangent.xyz = cross(v.normal, float3(0, 0, 1));
            v.tangent.w = -1;
            o.flatNormal = UnityObjectToWorldNormal(v.normal);
        }

        // Amber ground fog pooling in the low ground: thicker the deeper below its top and the further away.
        void groundfog(Input IN, SurfaceOutputStandard o, inout fixed4 color)
        {
            float depth = saturate((_GroundFogLevel.x - IN.worldPos.y) / _GroundFogLevel.y);
            float distance = length(IN.worldPos - _WorldSpaceCameraPos);
            float amount = depth * depth * (1 - exp(-distance * _GroundFogLevel.z)) * .85;
        #ifdef UNITY_PASS_FORWARDADD
            color.rgb *= 1 - amount;
        #else
            color.rgb = lerp(color.rgb, _GroundFog.rgb, amount);
        #endif
        }

        // Two scales of the same texture, mixed by the macro noise, hide the repeat.
        #define LAYER(albedo, detail, uv, mixAmount, a, d) \
        { \
            float2 uv1 = (uv); \
            float2 uv2 = float2(uv1.y, -uv1.x) * .37 + .19; \
            a = lerp(TILE(albedo, uv1), TILE(albedo, uv2), mixAmount); \
            d = lerp(TILE(detail, uv1), TILE(detail, uv2), mixAmount); \
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            float2 world = IN.worldPos.xz;
            float4 splat = tex2D(_Control, (world - _TerrainRect.xy) / _TerrainRect.zw);
            float4 macro = TILE(_Macro, world / 640.0);
            float mixAmount = saturate(macro.g * 1.6 - .3) * .55;

            float4 a0, a1, a2, a3, d0, d1, d2, d3;
            LAYER(_A0, _D0, world / _Tiling.x, mixAmount, a0, d0)
            LAYER(_A1, _D1, world / _Tiling.y, mixAmount, a1, d1)
            LAYER(_A2, _D2, world / _Tiling.z, mixAmount, a2, d2)
            LAYER(_A3, _D3, world / _Tiling.w, mixAmount, a3, d3)

            // Height blending: the taller material wins where two meet.
            float4 heights = float4(a0.a, a1.a, a2.a, a3.a);
            float4 score = splat * (.35 + heights);
            float top = max(max(score.x, score.y), max(score.z, score.w)) - .12;
            float4 w = max(score - top, 0) + 1e-4;
            w /= dot(w, 1);

            float3 albedo = a0.rgb * w.x + a1.rgb * w.y + a2.rgb * w.z + a3.rgb * w.w;
            float4 detail = d0 * w.x + d1 * w.y + d2 * w.z + d3 * w.w;

            // Steep ground is bare bedrock, projected from the side so it does not smear.
            float3 n = normalize(IN.flatNormal);
            float steep = smoothstep(.80, .62, n.y);
            if (steep > 0)
            {
                float2 side = abs(n.x) > abs(n.z) ? IN.worldPos.zy : IN.worldPos.xy;
                float4 ra = TILE(_RockA, side / _RockTiling);
                float4 rd = TILE(_RockD, side / _RockTiling);
                albedo = lerp(albedo, ra.rgb, steep);
                detail = lerp(detail, rd, steep);
            }

            // Large-scale tone variation.
            albedo *= lerp(.84, 1.12, macro.r);

            float2 normalXY = detail.rg * 2 - 1;
            // The racing line: packed, darker and smoother where the tyres have been.
            float wear = tex2D(_Wear, (world - _WearRect.xy) / _WearRect.zw).r;
            wear *= 1 - steep;
            albedo = lerp(albedo, albedo * float3(.58, .52, .48), saturate(wear * 1.1));
            normalXY *= 1 - wear * .55;

            o.Albedo = albedo;
            o.Normal = normalize(float3(normalXY, 1));
            o.Smoothness = saturate(detail.b + wear * .08);
            o.Occlusion = detail.a;
            o.Metallic = 0;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
