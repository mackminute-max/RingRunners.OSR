Shader "BurnWindow/VesperFacade"
{
    Properties
    {
        _Wall ("Wall", Color) = (.1,.13,.19,1)
        _Window ("Window", Color) = (.3,.8,1,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            float4 _Wall, _Window;
            struct App { float4 vertex : POSITION; float3 normal : NORMAL; };
            struct Varying
            {
                float4 position : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 normal : TEXCOORD1;
                UNITY_FOG_COORDS(2)
            };
            Varying Vert(App input)
            {
                Varying output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.world = mul(unity_ObjectToWorld, input.vertex).xyz;
                output.normal = UnityObjectToWorldNormal(input.normal);
                UNITY_TRANSFER_FOG(output,output.position);
                return output;
            }
            float Hash(float2 cell)
            {
                return frac(sin(dot(cell, float2(41.73, 87.11))) * 19137.831);
            }
            fixed4 Frag(Varying input) : SV_Target
            {
                const float3 night = float3(.16, .22, .31);
                float3 n = normalize(input.normal);
                float horizontal = abs(n.x) > abs(n.z) ? input.world.z : input.world.x;
                float wallId = abs(n.x) > abs(n.z) ? input.world.x : input.world.z;
                float2 grid = float2(horizontal * .25, input.world.y * .235);
                float2 f = frac(grid);
                float seed = Hash(floor(grid) + floor(wallId) * .23);
                float mask = step(.13,f.x) * step(f.x,.84) * step(.30,f.y) * step(f.y,.75) * step(abs(n.y),.25);
                float footprint = max(fwidth(grid.x), fwidth(grid.y));
                mask = lerp(mask, .30 * step(abs(n.y),.25), smoothstep(.14,1.2,footprint));
                float lit = lerp(step(.66,seed),.34,smoothstep(.22,1.2,footprint));
                float3 warm = lerp(_Window.rgb,float3(.98,.72,.40),step(.86,seed)*.57);
                float direction = abs(n.x) > .5 ? .64 : .91;
                float3 wall = _Wall.rgb * (direction + .35 * saturate(n.y)) + night * .12;
                wall *= lerp(1.0,.69,step(f.y,.08)*step(abs(n.y),.25));
                fixed4 color = fixed4(lerp(wall, lerp(wall*.66,warm,lit*.85),mask),1);
                UNITY_APPLY_FOG(input.fogCoord,color);
                return color;
            }
            ENDCG
        }
    }
}
