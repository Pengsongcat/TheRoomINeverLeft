Shader "TRINL/Study/Fragment"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            Cull Off ZWrite On ColorMask 0
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightPosition, _LightDirection;
            CBUFFER_START(UnityPerMaterial)
                float4 _Cut, _Offset;
            CBUFFER_END
            struct Varyings { float4 pos:SV_POSITION; float3 local:TEXCOORD0; };
            Varyings Vert(float3 vertex:POSITION, float3 normal:NORMAL)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(vertex);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 dir = normalize(_LightPosition - world);
                #else
                    float3 dir = _LightDirection;
                #endif
                o.pos = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(world, TransformObjectToWorldNormal(normal), dir)));
                float3x3 m = (float3x3)GetObjectToWorldMatrix();
                o.local = vertex * sqrt(m[0]*m[0]+m[1]*m[1]+m[2]*m[2]);
                return o;
            }
            float hash3(float3 p)
            {
                p = frac(p * float3(.1031,.1030,.0973));
                p += dot(p, p.yxz + 33.33);
                return frac((p.x + p.y) * p.z);
            }
            float field(float3 p)
            {
                float3 i = floor(p), t = smoothstep(0,1,frac(p));
                float2 v;
                [unroll] for(int k=0;k<2;++k)
                {
                    float3 q = i + float3(0,0,k);
                    v[k] = lerp(lerp(hash3(q),hash3(q+float3(1,0,0)),t.x),
                                lerp(hash3(q+float3(0,1,0)),hash3(q+float3(1,1,0)),t.x),t.y);
                }
                return lerp(v.x,v.y,t.z);
            }
            half4 Frag(Varyings i):SV_Target
            {
                float3 p = (i.local + _Offset.xyz) * _Cut.y + _Cut.z * float3(1.73,5.31,2.17);
                clip(.78*field(p)+.22*field(p*3.1)-_Cut.x);
                return 0;
            }
            ENDHLSL
        }
    }
}
