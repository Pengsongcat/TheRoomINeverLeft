Shader "TRINL/Study/Floor"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Style;
            CBUFFER_END
            struct Varyings { float4 pos:SV_POSITION; float3 world:TEXCOORD0; };
            Varyings Vert(float3 v:POSITION)
            {
                Varyings o;
                o.world = TransformObjectToWorld(v);
                o.pos = TransformWorldToHClip(o.world);
                return o;
            }
            float noiseAt(float2 p)
            {
                float3 q = frac(p.xyx * .1031);
                q += dot(q,q.yzx+33.33);
                return frac((q.x+q.y)*q.z);
            }
            // Sample only the spotlight's shadow, keeping its cone and falloff intact.
            float visibility(uint id, float3 p, float turn)
            {
                if (_Style.x == 0)
                    return GetAdditionalLight(id,p,1.0h.xxxx).shadowAttenuation;
                float sum = 0;
                [loop] for(int j=0;j<32;++j)
                {
                    float a = j*2.399963 + turn;
                    float2 delta = float2(cos(a),sin(a))*sqrt((j+.5)/32.)*_Style.x;
                    sum += GetAdditionalLight(id,p+float3(delta.x,0,delta.y),1.0h.xxxx).shadowAttenuation;
                }
                return sum/32.;
            }
            half4 Frag(Varyings i):SV_Target
            {
                InputData inputData = (InputData)0;
                inputData.positionWS = i.world;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.pos);
                float2 cell = floor(i.world.xz * 640);
                float n = noiseAt(cell);
                float3 p = i.world;
                p.xz += (float2(n,noiseAt(cell+79))-.5)*2*_Style.w;
                float3 total = 0;
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light lamp = GetAdditionalLight(lightIndex,i.world);
                    if (lamp.distanceAttenuation > 0)
                    {
                        float v = visibility(lightIndex,p,n*6.283185);
                        float edge = 4*v*(1-v);
                        v = lerp(1,v,_Style.y) + (n-.5)*_Style.z*(.18+edge);
                        total += lamp.color*lamp.distanceAttenuation*saturate(lamp.direction.y)*max(0,v);
                    }
                LIGHT_LOOP_END
                return half4(total,1);
            }
            ENDHLSL
        }
    }
}
