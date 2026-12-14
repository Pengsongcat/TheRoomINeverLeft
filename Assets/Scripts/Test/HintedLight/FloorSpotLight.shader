// Floor lit only by FloorSpotLight lamps (up to 6 at once, added together): a spot pool with cone edge and distance falloff, and a PCSS shadow
// (sharp at the contact point, softer the farther the occluder is above the floor). Black outside the light.
Shader "TRINL/Floor Spot Light"
{
    Properties
    {
        // Floor colour under the light. White = the light colour itself.
        _BaseColor("Floor Colour", Color) = (1, 1, 1, 1)
        // Alpha written with the light. 1 = opaque floor (desktop, projector output). 0 = the light is added
        // on top of passthrough in a headset, so unlit floor shows the real room.
        _Alpha("Output Alpha", Range(0, 1)) = 1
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
            #define FILTER_SAMPLES 48

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float _Alpha;
            CBUFFER_END

            #define MAX_LAMPS 6

            TEXTURE2D_ARRAY(_FSL_Depth);
            SamplerState fsl_point_clamp_sampler;
            int _FSL_Count;
            float4 _FSL_LampPosArray[MAX_LAMPS];
            float4 _FSL_LampFwdArray[MAX_LAMPS];
            float4x4 _FSL_LampVPArray[MAX_LAMPS];
            // rgb = colour, a = intensity scaled by level and aim distance squared
            float4 _FSL_LightArray[MAX_LAMPS];
            // x = cos(outer half angle), y = cos(inner half angle), z = tan(depth map half fov), w = range (m, 0 = none)
            float4 _FSL_ConeArray[MAX_LAMPS];
            // x = lamp radius (m), y = shadow strength, z = depth map texel size, w = near plane (m)
            float4 _FSL_ShadowArray[MAX_LAMPS];

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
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

            float Occluder(float2 uv, int lamp) { return SAMPLE_TEXTURE2D_ARRAY_LOD(_FSL_Depth, fsl_point_clamp_sampler, uv, lamp, 0).r; }

            // 1 = fully lit, 0 = fully shadowed.
            float Visibility(int k, float2 uv, float receiver, float turn)
            {
                float4 shadow = _FSL_ShadowArray[k];
                float lamp = shadow.x;
                float texel = shadow.z;
                float bias = .01 + receiver * .002;
                // Metres to depth map uv at a given distance from the lamp.
                float uvPerMetre = .5 / _FSL_ConeArray[k].z;

                // 1. Blocker search: how far from the lamp are the occluders between this point and the lamp disc?
                // The search assumes occluders no closer to the lamp than 10% of the way (low lamps sit close
                // to the objects), then is capped; a smaller search would cut off the outer penumbra.
                float nearest = max(receiver * .1, shadow.w);
                float search = clamp(lamp * (receiver - nearest) / receiver * uvPerMetre / nearest, 2 * texel, .25);
                float blockerSum = 0;
                float blockers = 0;
                [unroll] for (int i = 0; i < BLOCKER_SAMPLES; i++)
                {
                    float d = Occluder(uv + Vogel(i, BLOCKER_SAMPLES, turn) * search, k);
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
                    lit += Occluder(uv + Vogel(j, FILTER_SAMPLES, turn) * radius, k) >= receiver - bias;
                return lit / FILTER_SAMPLES;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 normal = normalize(input.normalWS);
                float turn = InterleavedGradientNoise(input.positionCS.xy, 0) * 6.2831853;
                float3 total = 0;
                [loop] for (int k = 0; k < min(_FSL_Count, MAX_LAMPS); k++)
                {
                    float3 toLamp = _FSL_LampPosArray[k].xyz - input.positionWS;
                    float3 fwd = _FSL_LampFwdArray[k].xyz;
                    float4 cone = _FSL_ConeArray[k];
                    float distSq = dot(toLamp, toLamp);
                    float3 l = toLamp * rsqrt(distSq);
                    float light = _FSL_LightArray[k].a * saturate(dot(normal, l)) *
                        smoothstep(cone.x, cone.y, dot(-l, fwd)) / distSq;
                    if (cone.w > 0)
                    {
                        // Smooth fade to zero at the range.
                        float fade = saturate(1 - distSq / (cone.w * cone.w));
                        light *= fade * fade;
                    }
                    if (light <= 0) continue;

                    float4 clip = mul(_FSL_LampVPArray[k], float4(input.positionWS, 1));
                    float2 uv = clip.xy / clip.w * .5 + .5;
                    float receiver = dot(-toLamp, fwd);
                    light *= lerp(1, Visibility(k, uv, receiver, turn), _FSL_ShadowArray[k].y);
                    total += _FSL_LightArray[k].rgb * light;
                }
                return half4(_BaseColor.rgb * total, _Alpha);
            }
            ENDHLSL
        }
    }
}
