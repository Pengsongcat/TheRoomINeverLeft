// Hand-drawn spotlight pool on the floor, added on top of the scene. Unlike the URP spot light, the
// angled look is not tied to a real lamp position: stretch, egg shape and far-side dimming are set directly.
// Spread, irregularity and patches turn the outlined pool into an uneven, edgeless spill of light.
Shader "TRINL/Drawn Spot Pool"
{
    Properties
    {
        // Overall fade, driven per renderer (e.g. by HintedLightSequence). 1 = full pool.
        _Level ("Level", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }
        Blend One One
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_ShadowTex);
            SAMPLER(sampler_ShadowTex);
            float4 _Color;
            float _Level;
            // xy = pool centre (world xz), zw = direction the light travels (unit, world xz)
            float4 _Target;
            // x = radius (m), y = edge softness, z = outline wobble, w = seed
            float4 _Shape;
            // x = stretch, y = egg, z = far dim
            float4 _Slant;
            // x = hot core, y = core size, z = edge warmth, w = use shadow
            float4 _Tone;
            // x = spread (edgeless falloff), y = irregularity (warped outline), z = fine patches, w = fine patches per metre
            float4 _Spill;
            // x = coarse patches, y = coarse patches per metre
            float4 _Coarse;
            // x = fine patch time, y = coarse patch time, z = shape morph, w = outline wobble slide
            float4 _Motion;
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            float Hash12(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
                float a = Hash12(i), b = Hash12(i + float2(1, 0));
                float c = Hash12(i + float2(0, 1)), d = Hash12(i + float2(1, 1));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            // Two rotated octaves: hides the square lattice that makes plain value noise look blocky.
            float Smooth(float2 p)
            {
                float2 a = float2(0.8 * p.x - 0.6 * p.y, 0.6 * p.x + 0.8 * p.y);
                float2 b = float2(0.28 * p.x + 0.96 * p.y, -0.96 * p.x + 0.28 * p.y) * 2.03 + 17.1;
                return Noise(a) * 0.7 + Noise(b) * 0.3;
            }

            float Hash13(float3 p3)
            {
                p3 = frac(p3 * 0.1031);
                p3 += dot(p3, p3.zyx + 31.32);
                return frac((p3.x + p3.y) * p3.z);
            }

            // Value noise in 3D; the third axis is time, so the pattern changes in place instead of sliding.
            float Noise3(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                float3 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
                float a = lerp(Hash13(i), Hash13(i + float3(1, 0, 0)), u.x);
                float b = lerp(Hash13(i + float3(0, 1, 0)), Hash13(i + float3(1, 1, 0)), u.x);
                float c = lerp(Hash13(i + float3(0, 0, 1)), Hash13(i + float3(1, 0, 1)), u.x);
                float d = lerp(Hash13(i + float3(0, 1, 1)), Hash13(i + float3(1, 1, 1)), u.x);
                return lerp(lerp(a, b, u.y), lerp(c, d, u.y), u.z);
            }

            // Rotated octaves, each evolving at its own rate, like a water surface shifting.
            float Evolving(float2 p, float t)
            {
                float2 a = float2(0.8 * p.x - 0.6 * p.y, 0.6 * p.x + 0.8 * p.y);
                float2 b = float2(0.28 * p.x + 0.96 * p.y, -0.96 * p.x + 0.28 * p.y) * 2.03 + 17.1;
                return Noise3(float3(a, t)) * 0.7 + Noise3(float3(b, t * 1.7 + 5.3)) * 0.3;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 dir = _Target.zw;
                float2 v = input.positionWS.xz - _Target.xy;
                // u runs along the light (positive = far side), w across it.
                float2 q = float2(dot(v, dir), dot(v, float2(-dir.y, dir.x)));
                q.x /= max(_Slant.x, 0.01);

                float radius = max(_Shape.x, 0.01);
                float along = clamp(q.x / radius, -1.0, 1.0);
                // Egg: the far side widens (positive) or narrows (negative).
                float r = radius * (1.0 + _Slant.y * along);
                float2 seed = _Shape.w * float2(12.9, 7.3);
                float2 n = q / max(length(q), 1e-4);
                // The outline bulges slide around the edge over time, so the outline slowly reshapes.
                float wobble = Smooth(n * 1.5 + seed + _Motion.w * float2(0.6, -0.4)) * 2.0 - 1.0;
                float2 p = q / (r * (1.0 + _Shape.z * wobble));

                // Irregular puddle: bend the shape with two layers of smooth noise so it spreads unevenly.
                float2 morph = _Motion.z * float2(1.0, 0.7);
                float2 warp = float2(Smooth(p * 0.9 + seed + 3.7 + morph), Smooth(p * 0.9 + seed + 41.2 - morph)) * 2.0 - 1.0;
                p += warp * 0.7 * _Spill.y;
                float d = length(p);

                float soft = max(_Shape.y, 0.002);
                float edged = 1.0 - smoothstep(1.0 - soft, 1.0 + soft * 0.35, d);
                // Spread: an edgeless fall-off that keeps fading well past the radius.
                float spill = exp(-d * d * 1.4);
                float pool = lerp(edged, spill, _Spill.x);

                // Hot core leans toward the near side as the far side dims.
                float2 c = q / r - float2(-0.3 * _Slant.z, 0.0);
                float core = exp(-dot(c, c) / max(2.0 * _Tone.y * _Tone.y, 1e-3));
                float level = pool * lerp(1.0, 0.25 + 0.75 * core, _Tone.x);
                level *= lerp(1.0, 1.0 - _Slant.z, saturate(0.5 + 0.5 * along));
                // Patches: brighter and darker areas in two layers (fine dapples, coarse blotches), sized in
                // metres on the floor. They stay in place and churn over time (time is the noise's extra axis).
                float2 world = input.positionWS.xz;
                float fine = Evolving(world * _Spill.w + seed + 63.0, _Motion.x);
                float coarse = Evolving(world * _Coarse.y + seed + 88.0, _Motion.y);
                level *= lerp(1.0, 0.35 + 1.3 * fine, _Spill.z);
                level *= lerp(1.0, 0.35 + 1.3 * coarse, _Coarse.x);

                float dim = 1.0 - sqrt(saturate(level));
                float3 tint = lerp(float3(1, 1, 1), float3(1.0, 0.62, 0.34), dim * _Tone.z);

                // Tree shadow laid over the pool the same way the spot cookie does (pool edge at 0.8 of the texture).
                float shadow = 1.0;
                if (_Tone.w > 0.5)
                    shadow = SAMPLE_TEXTURE2D(_ShadowTex, sampler_ShadowTex, 0.5 + 0.5 * 0.8 * q / radius).r;

                return half4(_Color.rgb * tint * level * shadow * _Level, 1.0);
            }
            ENDHLSL
        }
    }
}
