// Floor lit only by FloorSpotLight: a spot pool with cone edge and distance falloff, and a PCSS shadow
// (sharp at the contact point, softer the farther the occluder is above the floor). Black outside the light.
Shader "TRINL/Floor Spot Light"
{
    Properties
    {
        // Floor colour under the light. White = the light colour itself.
        _BaseColor("Floor Colour", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            #define BLOCKER_SAMPLES 16
            #define FILTER_SAMPLES 32

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
            CBUFFER_END

            TEXTURE2D(_FSL_Depth);
            SamplerState fsl_point_clamp_sampler;
            float3 _FSL_LampPos;
            float3 _FSL_LampFwd;
            float4x4 _FSL_LampVP;
            // rgb = colour, a = intensity scaled by aim distance squared
            float4 _FSL_Light;
            // x = cos(outer half angle), y = cos(inner half angle), z = tan(depth map half fov)
            float4 _FSL_Cone;
            // x = lamp radius (m), y = shadow strength, z = depth map texel size, w = near plane (m)
            float4 _FSL_Shadow;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            // Point i of n on a disc (golden-angle spiral), turned by a per-pixel angle to trade banding for grain.
            float2 Vogel(int i, int n, float turn)
            {
                float r = sqrt((i + .5) / n);
                float a = i * 2.39996323 + turn;
                return r * float2(cos(a), sin(a));
            }

            float Occluder(float2 uv) { return SAMPLE_TEXTURE2D_LOD(_FSL_Depth, fsl_point_clamp_sampler, uv, 0).r; }

            // 1 = fully lit, 0 = fully shadowed.
            float Visibility(float2 uv, float receiver, float turn)
            {
                float lamp = _FSL_Shadow.x;
                float texel = _FSL_Shadow.z;
                float bias = .01 + receiver * .002;
                // Metres to depth map uv at a given distance from the lamp.
                float uvPerMetre = .5 / _FSL_Cone.z;

                // 1. Blocker search: how far from the lamp are the occluders between this point and the lamp disc?
                // The search assumes occluders no closer to the lamp than 35% of the way, then is capped.
                float nearest = max(receiver * .35, _FSL_Shadow.w);
                float search = clamp(lamp * (receiver - nearest) / receiver * uvPerMetre / nearest, 2 * texel, .1);
                float blockerSum = 0;
                float blockers = 0;
                [unroll] for (int i = 0; i < BLOCKER_SAMPLES; i++)
                {
                    float d = Occluder(uv + Vogel(i, BLOCKER_SAMPLES, turn) * search);
                    if (d < receiver - bias) { blockerSum += d; blockers += 1; }
                }
                if (blockers == 0) return 1;

                // 2. Penumbra width on the floor grows with the gap between occluder and floor.
                float blocker = blockerSum / blockers;
                float penumbra = lamp * (receiver - blocker) / blocker;
                float radius = max(penumbra * uvPerMetre / receiver, 1.5 * texel);

                // 3. Soft comparison over that radius.
                float lit = 0;
                [unroll] for (int j = 0; j < FILTER_SAMPLES; j++)
                    lit += Occluder(uv + Vogel(j, FILTER_SAMPLES, turn) * radius) >= receiver - bias;
                return lit / FILTER_SAMPLES;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 toLamp = _FSL_LampPos - input.positionWS;
                float distSq = dot(toLamp, toLamp);
                float3 l = toLamp * rsqrt(distSq);
                float cone = smoothstep(_FSL_Cone.x, _FSL_Cone.y, dot(-l, _FSL_LampFwd));
                float facing = saturate(dot(normalize(input.normalWS), l));
                float light = _FSL_Light.a * facing * cone / distSq;
                if (light <= 0) return half4(0, 0, 0, 1);

                float4 clip = mul(_FSL_LampVP, float4(input.positionWS, 1));
                float2 uv = clip.xy / clip.w * .5 + .5;
                float receiver = dot(-toLamp, _FSL_LampFwd);
                float turn = InterleavedGradientNoise(input.positionCS.xy, 0) * 6.2831853;
                float visibility = Visibility(uv, receiver, turn);
                light *= lerp(1, visibility, _FSL_Shadow.y);

                return half4(_BaseColor.rgb * _FSL_Light.rgb * light, 1);
            }
            ENDHLSL
        }
    }
}
