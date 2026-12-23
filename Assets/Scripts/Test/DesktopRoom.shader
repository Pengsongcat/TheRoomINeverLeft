Shader "TRINL/Desktop Room"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Cull Front
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 local : TEXCOORD0;
                float3 normal : TEXCOORD1;
            };

            Varyings Vert(float3 position : POSITION, float3 normal : NORMAL)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(position);
                o.local = position;
                o.normal = normal;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 p = i.local;
                float2 edge = 0.5 - abs(p.xz);
                float3 color;
                if (abs(i.normal.y) > 0.5)
                {
                    float2 metres = TransformObjectToWorld(p).xz;
                    float2 gridDistance = abs(frac(metres + 0.5) - 0.5) / max(fwidth(metres), 0.0001);
                    float grid = 1 - smoothstep(0.25, 1.15, min(gridDistance.x, gridDistance.y));
                    color = p.y > 0 ? float3(0.24, 0.23, 0.21) : float3(0.12, 0.105, 0.09) + grid * 0.035;
                    color *= 0.55 + 0.45 * smoothstep(0, 0.07, min(edge.x, edge.y));
                }
                else
                {
                    float h = p.y + 0.5;
                    float side = max(edge.x, edge.y);
                    color = float3(0.26, 0.245, 0.22) * (1 + dot(i.normal, float3(0.18, 0, -0.16)));
                    color *= 0.66 + 0.34 * smoothstep(0, 0.2, side);
                    color *= 0.53 + 0.47 * smoothstep(0, 0.45, h);
                    color *= 1 - 0.25 * smoothstep(0.85, 1, h);
                    if (h < 0.03) color *= 0.38;
                }
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
