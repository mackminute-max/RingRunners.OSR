// The optional picture filters: 0 painted, 1 comic outline, 2 CRT lines.
Shader "Hidden/BurnWindow/VideoFilters"
{
    Properties { _MainTex ("Picture", 2D) = "white" {} }
    CGINCLUDE
    #include "UnityCG.cginc"
    sampler2D _MainTex;
    float4 _MainTex_TexelSize;
    sampler2D_float _Geometry;
    float _VehicleRadius, _TrackRadius, _Strength, _Radius;

    float Grain(float2 p)
    {
        float2 cell = floor(p), f = frac(p);
        f = f * f * (3 - 2 * f);
        float4 n = frac(sin(float4(dot(cell, float2(127.1, 311.7)), dot(cell + float2(1, 0), float2(127.1, 311.7)),
            dot(cell + float2(0, 1), float2(127.1, 311.7)), dot(cell + 1, float2(127.1, 311.7)))) * 43758.5453);
        return lerp(lerp(n.x, n.y, f.x), lerp(n.z, n.w, f.x), f.y);
    }

    // Kuwahara: take the average of whichever neighbouring quarter varies least, which keeps edges soft but clear.
    float4 Painted(v2f_img i) : SV_Target
    {
        float3 original = tex2D(_MainTex, i.uv).rgb;
        // Wobble the sample point in small patches, like the edge of a brush stroke.
        float2 pixel = i.uv * _MainTex_TexelSize.zw / max(1.0, _MainTex_TexelSize.w / 720.0);
        float2 brush = float2(Grain(pixel / 11.0), Grain(pixel / 11.0 + 19.3)) - 0.5;
        float2 uv = i.uv + brush * _Radius * 0.55 * _MainTex_TexelSize.xy;
        float3 best = original;
        float least = 1e9;
        for (int quarter = 0; quarter < 4; quarter++)
        {
            float2 side = float2(quarter == 0 || quarter == 2 ? -1 : 1, quarter < 2 ? -1 : 1);
            float3 sum = 0, squares = 0;
            for (int x = 0; x <= 3; x++)
                for (int y = 0; y <= 3; y++)
                {
                    float2 offset = side * float2(x, y) / 3.0 * _Radius * _MainTex_TexelSize.xy;
                    float3 c = tex2Dlod(_MainTex, float4(uv + offset, 0, 0)).rgb;
                    sum += c;
                    squares += c * c;
                }
            float3 mean = sum / 16.0;
            float3 spread = abs(squares / 16.0 - mean * mean);
            float total = spread.r + spread.g + spread.b;
            if (total < least)
            {
                least = total;
                best = mean;
            }
        }
        // A soft glow from the surroundings, a little richer colour and the tooth of the paper.
        float3 soft = 0;
        for (int d = 0; d < 8; d++)
        {
            float angle = d * 0.7854;
            soft += tex2Dlod(_MainTex, float4(uv + float2(cos(angle), sin(angle)) * _Radius * 2.5 * _MainTex_TexelSize.xy, 0, 0)).rgb;
        }
        float3 colour = lerp(best, soft / 8.0, 0.3);
        colour = lerp(dot(colour, float3(0.299, 0.587, 0.114)).xxx, colour, 1.15);
        colour *= 1 + (Grain(pixel / 2.5) - 0.5) * 0.07 + (Grain(pixel / float2(26.0, 9.0)) - 0.5) * 0.08;
        return float4(saturate(lerp(original, colour, saturate(_Strength * 1.4))), 1);
    }

    float4 Geometry(float2 uv)
    {
        return tex2Dlod(_Geometry, float4(uv, 0, 0));
    }

    // Inverse depth changes evenly across a flat surface, so a bend in it is a real edge.
    float Edge(float2 uv, float4 centre, float radius, bool vehicle)
    {
        // Thinner lines on far things, so a distant car does not turn into a black blot.
        radius *= clamp(abs(centre.a) * 22.0, 0.45, 1.0);
        static const float2 directions[4] = { float2(1, 0), float2(0, 1), float2(0.707, 0.707), float2(0.707, -0.707) };
        float middle = abs(centre.a);
        float edge = 0;
        for (int d = 0; d < 4; d++)
        {
            float2 offset = directions[d] * radius * _MainTex_TexelSize.xy;
            float4 a = Geometry(uv + offset), b = Geometry(uv - offset);
            // The track's line weight never draws a vehicle's silhouette.
            if (!vehicle && (a.a < 0 || b.a < 0 || centre.a < 0))
                continue;
            float near = max(middle, max(abs(a.a), abs(b.a)));
            float bend = abs(abs(a.a) + abs(b.a) - 2 * middle) / max(near, 1e-5);
            edge = max(edge, smoothstep(0.02, 0.05, bend));
            // A sharp change of surface direction, such as a panel corner.
            if (middle > 0 && abs(a.a) > 0 && abs(b.a) > 0)
                edge = max(edge, smoothstep(0.35, 0.6, 1 - dot(a.rgb, b.rgb)) * step(1.0 / 160.0, middle));
            // Fade out in the far distance so it does not turn solid black.
            edge *= vehicle ? smoothstep(1.0 / 900.0, 1.0 / 350.0, near) : smoothstep(1.0 / 260.0, 1.0 / 45.0, near);
        }
        return edge;
    }

    float4 Outline(v2f_img i) : SV_Target
    {
        float2 uv = i.uv;
        float3 colour = tex2D(_MainTex, uv).rgb;
        #if UNITY_UV_STARTS_AT_TOP
        if (_MainTex_TexelSize.y < 0)
            uv.y = 1 - uv.y;
        #endif
        float4 centre = Geometry(uv);
        float edge = 0;
        bool vehicleNear = centre.a < 0;
        if (_VehicleRadius > 0)
        {
            float2 reach = _VehicleRadius * _MainTex_TexelSize.xy;
            vehicleNear = vehicleNear || Geometry(uv + float2(reach.x, 0)).a < 0 || Geometry(uv - float2(reach.x, 0)).a < 0 ||
                Geometry(uv + float2(0, reach.y)).a < 0 || Geometry(uv - float2(0, reach.y)).a < 0;
            if (vehicleNear)
                edge = Edge(uv, centre, _VehicleRadius, true);
        }
        if (_TrackRadius > 0 && centre.a >= 0)
            edge = max(edge, Edge(uv, centre, _TrackRadius, false));
        return float4(colour * (1 - edge), 1);
    }

    // Scanlines, a faint colour mask, slight colour fringing and darker corners.
    float4 Crt(v2f_img i) : SV_Target
    {
        float2 centred = i.uv - 0.5;
        float2 fringe = centred * _MainTex_TexelSize.xy * 6 * _Strength;
        float3 colour;
        colour.r = tex2D(_MainTex, i.uv + fringe).r;
        colour.g = tex2D(_MainTex, i.uv).g;
        colour.b = tex2D(_MainTex, i.uv - fringe).b;
        float2 pixel = i.uv * _MainTex_TexelSize.zw;
        float period = max(3.0, round(_MainTex_TexelSize.w / 360.0));
        float scan = 0.5 + 0.5 * cos(pixel.y / period * 6.28318);
        colour *= 1 - _Strength * 0.55 * (1 - scan);
        float column = fmod(floor(pixel.x), 3.0);
        float3 mask = column < 1 ? float3(1.08, 0.92, 0.92) : column < 2 ? float3(0.92, 1.08, 0.92) : float3(0.92, 0.92, 1.08);
        colour *= lerp(1, mask, _Strength);
        colour *= 1 + 0.22 * _Strength;
        colour *= 1 - _Strength * 0.7 * dot(centred, centred);
        return float4(saturate(colour), 1);
    }
    ENDCG

    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Painted
            #pragma target 3.0
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Outline
            #pragma target 3.0
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Crt
            #pragma target 3.0
            ENDCG
        }
    }
}
