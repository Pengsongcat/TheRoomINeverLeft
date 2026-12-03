// Lamp-head profile for a URP spot light cookie: a PAR-like slightly uneven oval with a hot core,
// a warmer edge and a faint spill around it, multiplied by an optional tree shadow texture.
// Near/far differences come from tilting the real light, not from this texture. The cookie square spans the outer spot cone, so radius 1 here
// is the cone edge; the pool sits inside it and its halo fades out before the edge.
Shader "Hidden/TRINL/SpotBeamCookie"
{
    Properties { _MainTex ("", 2D) = "white" {} }
    SubShader
    {
        ZTest Always Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Frag
            #include "UnityCG.cginc"

            sampler2D _ShadowTex;
            // x = use shadow, y = pool radius, z = edge softness, w = seed
            float4 _Shape;
            // x = oval stretch, y = oval angle (rad), z = outline wobble, w = wobble scale
            float4 _Oval;
            // x = hot core, y = core size, z = edge warmth, w = halo
            float4 _Tone;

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

            // Two smooth octaves only: a defocused lens leaves no fine fractal detail.
            float Smooth(float2 p)
            {
                // Rotated octaves hide the lattice that makes value noise look blocky.
                float2 a = float2(0.8 * p.x - 0.6 * p.y, 0.6 * p.x + 0.8 * p.y);
                float2 b = float2(0.28 * p.x + 0.96 * p.y, -0.96 * p.x + 0.28 * p.y) * 2.03 + 17.1;
                return Noise(a) * 0.7 + Noise(b) * 0.3;
            }

            float4 Frag(v2f_img i) : SV_Target
            {
                float2 seed = _Shape.w * float2(12.9, 7.3);
                float2 p = i.uv * 2.0 - 1.0;

                // PAR lamps throw an oval: squash along a rotated axis.
                float s, c;
                sincos(_Oval.y, s, c);
                float2 q = float2(c * p.x + s * p.y, -s * p.x + c * p.y);
                q.x /= max(_Oval.x, 0.01);
                float r = length(q);

                // Uneven outline: the radius drifts with direction (noise on the unit circle, no seam).
                float2 dir = q / max(r, 1e-4);
                float wobble = Smooth(dir * _Oval.w + seed) * 2.0 - 1.0;
                float radius = _Shape.y * (1.0 + _Oval.z * wobble);
                float d = r / max(radius, 1e-4);

                float soft = max(_Shape.z, 0.002);
                float pool = 1.0 - smoothstep(1.0 - soft, 1.0 + soft * 0.35, d);

                // Brightness falls from a hot core toward the edge.
                float core = exp(-d * d / max(2.0 * _Tone.y * _Tone.y, 1e-3));
                float level = pool * lerp(1.0, 0.25 + 0.75 * core, _Tone.x);

                // Halo: spill that spreads past the outline and dies out before the cone edge.
                float outside = max(d - 1.0, 0.0);
                float halo = _Tone.w * exp(-outside * outside / 0.08) * (1.0 - smoothstep(0.55, 0.98, length(p)));
                level += halo * (1.0 - pool);

                // One colour temperature, but the dim parts (edge, spill) read a deeper amber.
                float dim = 1.0 - sqrt(saturate(level));
                float3 tint = lerp(float3(1, 1, 1), float3(1.0, 0.62, 0.34), dim * _Tone.z);

                float shadow = _Shape.x > 0.5 ? tex2D(_ShadowTex, i.uv).r : 1.0;
                return float4(tint * level * shadow, 1.0);
            }
            ENDCG
        }
    }
}
