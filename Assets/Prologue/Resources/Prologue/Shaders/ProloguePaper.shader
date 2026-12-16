Shader "Prologue/Paper" {
    Properties {
        _MainTex ("Paper", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Reveal ("Reveal", Range(0,1)) = 1
        _Soft ("Soft", Range(0.005,0.5)) = 0.11
        _Seed ("Seed", Float) = 0
    }
    SubShader {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest Always Blend SrcAlpha OneMinusSrcAlpha
        Pass {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            struct v2f { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float4 color:COLOR; };
            sampler2D _MainTex;
            float4 _Color;
            float _Reveal, _Soft, _Seed;
            v2f vert(appdata_full v) {
                v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord.xy; o.color = v.color; return o;
            }
            float hash21(float2 p) {
                float3 q = frac(p.xyx * float3(0.1031, 0.1030, 0.0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }
            float noise2(float2 p) {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(hash21(i), hash21(i + float2(1, 0)), f.x),
                            lerp(hash21(i + float2(0, 1)), hash21(i + 1), f.x), f.y);
            }
            float4 frag(v2f i) : SV_Target {
                float2 uv = i.uv;
                float4 tex = tex2D(_MainTex, uv);
                // 沿纸纹扩散：低频大块 + 中频毛边 + 细纹拉丝
                float2 q = uv * float2(1.0, 0.25);
                float n = 0.56 * noise2(q * 3.6 + float2(_Seed, _Seed * 0.7))
                        + 0.28 * noise2(uv * float2(9.0, 5.0) + float2(_Seed * 1.3, 2.1))
                        + 0.16 * noise2(uv * float2(26.0, 9.0) + float2(4.2, _Seed));
                float streak = noise2(float2(uv.x * 30.0, uv.y * 4.0) + _Seed) * 0.06;
                float v = saturate(n + streak);
                float thresh = lerp(-0.16, 1.16, saturate(_Reveal));
                float a = smoothstep(0.0, _Soft, thresh - v);
                float edge = smoothstep(0.0, 0.22, thresh - v) * (1.0 - smoothstep(0.22, 0.55, thresh - v));
                float3 col = tex.rgb * _Color.rgb * i.color.rgb;
                col += edge * float3(0.03, 0.025, 0.015);
                float alpha = tex.a * _Color.a * i.color.a * a;
                return float4(col, alpha);
            }
            ENDCG
        }
    }
}
