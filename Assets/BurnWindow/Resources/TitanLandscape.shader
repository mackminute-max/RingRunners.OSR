Shader "BurnWindow/TitanLandscape"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _Water ("Water", Range(0,1)) = 0
        _BiomePalette ("Biome palette", Range(0,1)) = 0
        _TerrainProfile ("Titan terrain profile", Float) = 0
        _TerrainSun ("Diffuse light direction", Vector) = (-.46,.27,.85,0)
        _Airlight ("Horizon airlight", Color) = (.66,.44,.277,1)
        _Extinction ("Distance haze", Float) = .001
        _Sand ("Ground", Color) = (1,1,1,1)
        _Stone ("Rock", Color) = (1,1,1,1)
        _Liquid ("Lake", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            fixed4 _Color;
            float _Water;
            float _BiomePalette;
            float _TerrainProfile;
            float3 _TerrainSun;
            fixed4 _Airlight;
            float _Extinction;
            fixed4 _Sand;
            fixed4 _Stone;
            fixed4 _Liquid;
            struct Vertex
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                fixed4 color : COLOR;
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                UNITY_FOG_COORDS(2)
                float3 surface : TEXCOORD3;
            };

            Varyings Vert(Vertex input)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.world = mul(unity_ObjectToWorld, input.vertex).xyz;
                output.normal = UnityObjectToWorldNormal(input.normal);
                output.surface = input.color.rgb;
                UNITY_TRANSFER_FOG(output, output.position);
                return output;
            }

            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = smoothstep(0.0, 1.0, frac(p));
                float4 phases = dot(i, float2(127.1, 311.7)) + float4(0, 127.1, 311.7, 438.8);
                float4 h = frac(sin(phases) * 43758.5453);
                return lerp(lerp(h.x, h.y, f.x), lerp(h.z, h.w, f.x), f.y);
            }

            float SedimentNoise(float2 sample)
            {
                float2 cell = floor(sample);
                float2 offset = frac(sample);
                float2 blend = offset * offset * offset * (offset * (offset * 6.0 - 15.0) + 10.0);
                float4 phases = dot(cell, float2(141.1, 269.5)) + float4(0.0, 141.1, 269.5, 410.6);
                float4 angle = frac(sin(phases) * 43758.5453) * 6.2831853;
                float4 gradients = cos(angle) * (offset.x - float4(0.0, 1.0, 0.0, 1.0)) +
                    sin(angle) * (offset.y - float4(0.0, 0.0, 1.0, 1.0));
                return saturate(.5 + .78 * lerp(lerp(gradients.x, gradients.y, blend.x),
                    lerp(gradients.z, gradients.w, blend.x), blend.y));
            }

            float FilteredWave(float phase)
            {
                // Fade ripples whose projected wavelength approaches the pixel footprint.
                return sin(phase) * (1.0 - smoothstep(.35, 2.6, fwidth(phase)));
            }

            float3 DuneColor(float3 world, float3 normal, float2 surface)
            {
                float2 wind = float2(dot(world.xz, float2(.86, -.51)), dot(world.xz, float2(.51, .86)));
                float patches = SedimentNoise(wind * float2(.019, .008));
                float mottling = SedimentNoise(wind * float2(.069, .028) + float2(4.0, 11.0));
                float warp = 2.4 * sin(wind.y * .047) + 4.3 * patches + 1.7 * mottling;
                float ripple = .64 * FilteredWave(wind.x * 1.26 + warp) +
                    .36 * FilteredWave(wind.x * 2.17 - wind.y * .17 - warp);
                float grit = Noise(wind * float2(.57, .24));
                grit = lerp(grit, .5, smoothstep(.3, 1.4, max(fwidth(wind.x * .57), fwidth(wind.y * .24))));
                float rippledSand = ripple * lerp(.026, .083, mottling) + (grit - .5) * .055;
                float3 sand = _Sand.rgb * (.91 + .20 * patches + .12 * mottling + rippledSand);

                float strata = SedimentNoise(float2(world.y * .166 + wind.y * .019, wind.x * .026));
                float fracture = SedimentNoise(wind * float2(.085, .052) + world.y * .061);
                float seam = Noise(wind * float2(.24, .16) + world.y * .15);
                seam = lerp(seam, .5, smoothstep(.32, 1.25, max(fwidth(wind.x * .24), fwidth(wind.y * .16))));
                float3 rock = _Stone.rgb * (.77 + .18 * strata + .11 * fracture + .08 * seam);
                float3 albedo = lerp(sand, rock, smoothstep(.08, .89, surface.x));

                float incident = dot(normal, normalize(float3(-.46, .27, .85)));
                float direct = smoothstep(-.27, .70, incident) * lerp(.27, 1.0, surface.y);
                float sky = lerp(.78, 1.0, saturate(normal.y));
                // Keep broad amber illumination in the lee and tint the remaining direct light warm.
                return albedo * (sky * float3(.58, .60, .64) + direct * float3(.65, .58, .47));
            }

            float3 LiquidColor(float3 world, float3 view)
            {
                float2 p = world.xz;
                float drift = _Time.y * .24;
                float swell = FilteredWave(p.y * .132 + sin(p.x * .021) * 1.1 + drift);
                float ripple = FilteredWave(p.y * .48 + p.x * .073 - drift * 1.17);
                float veil = SedimentNoise(p * float2(.041, .103) + drift * .14);
                float3 normal = normalize(float3(.006 * ripple, 1.0, .027 * swell + .012 * ripple));
                float3 reflectRay = reflect(-view, normal);
                float skyReflection = pow(1.0 - saturate(dot(view, normal)), 3.6);
                float glow = pow(saturate(dot(normalize(_TerrainSun), reflectRay)), 52.0);
                float banding = smoothstep(.22, .82, veil + ripple * .11) * (.66 + .34 * skyReflection);
                float3 air = _Airlight.rgb * lerp(.39, .72, banding);
                float3 color = lerp(_Liquid.rgb * (.87 + .27 * veil), air, skyReflection * .79);
                return color + glow * (.28 + .52 * banding) * float3(.51, .29, .13);
            }

            float3 RegionalTerrain(float3 world, float3 normal, float3 surface, float3 view)
            {
                float2 p = world.xz;
                float scale = max(fwidth(p.x), fwidth(p.y));
                float relief = SedimentNoise(p * .024 + world.y * .034);
                float grain = lerp(SedimentNoise(p * .34 + world.y * .23), .5, smoothstep(.7, 4.5, scale));
                float sandBands = SedimentNoise(float2(p.x * .043 + p.y * .016, p.y * .061));
                float3 sediment = _Sand.rgb * (.80 + .28 * sandBands + .13 * grain);
                float strata = SedimentNoise(float2(p.x * .011 + p.y * .018, world.y * .25 + relief * 1.9));
                float canyon = step(4.5, _TerrainProfile);
                float layers = SedimentNoise(float2(p.x * .009 + p.y * .013, world.y * .32 + relief * 1.35));
                float3 bedrock = _Stone.rgb * (.66 + .28 * strata + .21 * relief + .09 * grain);
                bedrock *= lerp(1.0, .77 + .46 * layers, canyon);
                float grade = 1.0 - saturate(normal.y);
                float3 color = lerp(sediment, bedrock, smoothstep(.13, .89, surface.x + grade * .34));

                float3 sun = normalize(_TerrainSun);
                float sky = lerp(.67, 1.0, saturate(normal.y));
                float direct = smoothstep(-.22, .75, dot(normal, sun)) * lerp(.30, 1.0, surface.y);
                float storm = step(2.5, _TerrainProfile) * (1.0 - step(3.5, _TerrainProfile));
                color *= sky * float3(.56, .58, .62) + direct * lerp(float3(.66, .55, .44),
                    float3(.36, .34, .30), storm);
                float film = surface.z * smoothstep(.16, .74, relief + .32 * grain);
                float glint = pow(saturate(dot(reflect(-view, normal), sun)), lerp(18.0, 6.0, storm));
                float grazing = pow(1.0 - saturate(dot(normal, view)), 2.8);
                float runoff = storm * smoothstep(.48, .88, surface.z) * lerp(.40, 1.0, sandBands);
                color *= 1.0 - film * lerp(.32, .49, storm);
                color += (film * (glint * .18 + grazing * .072) + runoff * (.044 + .19 * grazing)) *
                    float3(1.0, .74, .50);

                if (_TerrainProfile > 3.5 && _TerrainProfile < 4.5)
                {
                    float drift = _Time.y * .16;
                    float dust = SedimentNoise(float2((p.x * .30 + p.y) * .003, p.x * .012 - drift));
                    color = lerp(color, _Airlight.rgb * .91, smoothstep(.59, .88, dust) * .28);
                }
                return color;
            }

            float3 RegionalAirlight(float3 color, float3 world)
            {
                float range = length(world - _WorldSpaceCameraPos);
                float extinction = range * _Extinction;
                if (_TerrainProfile > 3.5 && _TerrainProfile < 4.5)
                {
                    // Crosswind carries two broad dust banks across the middle and closing sectors.
                    float3 midpoint = lerp(_WorldSpaceCameraPos, world, .58);
                    float sweep = midpoint.z + midpoint.x * .32 + sin(_Time.y * .13) * 72.0;
                    float bank = max(1.0 - smoothstep(100.0, 620.0, abs(sweep - 1680.0)),
                        1.0 - smoothstep(80.0, 560.0, abs(sweep - 4170.0)));
                    float breakup = SedimentNoise(midpoint.xz * float2(.005, .012) + _Time.y * .035);
                    extinction += bank * (1.0 - exp(-range * .0031)) * (.31 + .31 * breakup);
                }
                return lerp(color, _Airlight.rgb, 1.0 - exp(-extinction * extinction));
            }

            fixed4 Frag(Varyings input) : SV_Target
            {
                float3 world = input.world;
                float3 view = normalize(_WorldSpaceCameraPos - world);
                float3 color;
                if (_Water > .5 && _TerrainProfile > 1.5)
                    color = LiquidColor(world, view);
                else if (_Water > 0.5)
                {
                    float distant = pow(1.0 - saturate(view.y), 4.0);
                    float drift = _Time.y * 0.36;
                    float swell = sin(world.z * 0.17 + sin(world.x * 0.050) * 1.2 + drift);
                    float ripple = sin(world.z * 0.46 + world.x * 0.056 - drift * 1.2);
                    float glintMask = smoothstep(0.25, 0.85, Noise(world.xz * float2(0.025, 0.15) + drift * 0.08));
                    float glints = smoothstep(0.63, 0.98, swell * 0.58 + ripple * 0.42) * glintMask;
                    float3 deep = float3(0.12, 0.10, 0.13);
                    float3 reflected = float3(0.42, 0.23, 0.18);
                    color = lerp(deep, reflected, distant * 0.84);
                    color += float3(0.40, 0.22, 0.14) * glints * (0.25 + 0.40 * distant);
                    float3 lake = _Liquid.rgb * (0.25 + distant * 0.57) + _Liquid.bgr * glints * 0.35;
                    color = lerp(color, lake, _BiomePalette);
                }
                else if (_TerrainProfile > 1.5)
                    color = RegionalTerrain(world, normalize(input.normal), input.surface, view);
                else if (_TerrainProfile > 0.5)
                    color = DuneColor(world, normalize(input.normal), input.surface.xy);
                else
                {
                    float3 normal = normalize(input.normal);
                    float daylight = dot(normal, normalize(float3(-0.62, 0.60, -0.53)));
                    float midtone = smoothstep(0.09, 0.24, daylight);
                    float lit = smoothstep(0.46, 0.61, daylight);
                    float slope = 1.0 - saturate(normal.y);
                    float patches = Noise(world.xz * 0.018) * 0.82 + Noise(world.xz * 0.071) * 0.18;
                    float bedding = smoothstep(0.36, 0.76, sin(world.y * 0.31 + Noise(world.xz * 0.012) * 1.8));
                    float3 sand = lerp(float3(0.72, 0.36, 0.15), float3(0.94, 0.57, 0.28), smoothstep(0.20, 0.79, patches));
                    float3 rock = lerp(float3(0.55, 0.24, 0.19), float3(0.74, 0.38, 0.24), patches);
                    sand = lerp(sand, _Sand.rgb * lerp(0.66, 1.0, patches), _BiomePalette);
                    rock = lerp(rock, _Stone.rgb * lerp(0.74, 1.13, patches), _BiomePalette);
                    float beach = (1.0 - _BiomePalette) * (1.0 - smoothstep(0.18, 3.6, max(world.y, 0.0)));
                    color = lerp(sand, rock, smoothstep(0.10, 0.65, slope));
                    color += beach * float3(0.11, 0.063, 0.027);
                    color -= bedding * slope * float3(0.084, 0.045, 0.023);
                    color *= lerp(float3(0.67, 0.62, 0.68), float3(0.89, 0.82, 0.78), midtone);
                    color *= lerp(float3(0.97, 0.94, 0.97), float3(1.12, 1.12, 1.10), lit);
                }

                fixed4 output = fixed4(color * _Color.rgb, 1);
                if (_TerrainProfile > 1.5)
                    output.rgb = RegionalAirlight(output.rgb, world);
                else
                {
                    UNITY_APPLY_FOG(input.fogCoord, output);
                }
                return output;
            }
            ENDCG
        }
    }
}
