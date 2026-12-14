Shader "Prologue/Palm" {
    Properties {
        _MainTex ("Palm Mask", 2D) = "black" {}
        _KiraTex ("Kira RGBA", 2D) = "black" {}
        _Strength ("Strength", Range(0,1)) = 0
        _Hover ("Hover", Range(0,1)) = 0
        _PLTime ("Time", Float) = 0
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
            sampler2D _MainTex, _KiraTex;
            float _Strength, _Hover, _PLTime;
            v2f vert(appdata_full v) {
                v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord.xy; o.color = v.color; return o;
            }
            float hash21(float2 p) {
                float3 q = frac(p.xyx * float3(0.1031, 0.1030, 0.0973));
                q += dot(q, q.yz + 33.33);
                return frac((q.x + q.y) * q.z);
            }
            float4 frag(v2f i) : SV_Target {
                float2 uv = i.uv;
                float mask = tex2D(_MainTex, uv).a;
                float ka = tex2D(_KiraTex, uv).a;
                // 与手部 alpha 相交，光不溢出轮廓
                float m = mask * smoothstep(0.15, 0.75, ka);
                if (m < 0.002) return float4(0, 0, 0, 0);
                float t = _PLTime;
                float2 p = uv * float2(1672.0 / 941.0, 1.0) * 7.0;
                // 掌心缓慢流动的柔光
                float flow = 0.55 + 0.45 * sin(p.x * 1.1 + p.y * 1.6 + t * 0.65 + sin(p.y * 2.1 - t * 0.4) * 1.1);
                float breathe = 0.72 + 0.28 * sin(t * 1.7);
                float glow = m * (0.32 + 0.68 * flow) * breathe;
                // 细小光点：32px 网格，缓慢上升、明灭
                float2 gp = uv * float2(1672.0 / 30.0, 941.0 / 30.0);
                float2 cell = floor(gp);
                float2 f = frac(gp) - 0.5;
                float h = hash21(cell + 3.7);
                float2 jit = float2(hash21(cell + 11.3), hash21(cell + 23.9)) - 0.5;
                float2 d = f - jit * 0.55;
                d.y += 0.28 * (frac(t * (0.11 + 0.10 * h) + h * 5.0) - 0.5);
                float twinkle = 0.35 + 0.65 * pow(max(0.0, sin((t * (0.6 + 0.5 * h) + h * 9.0))), 2.0);
                float rad = 0.045 + 0.035 * hash21(cell + 5.1);
                float spark = smoothstep(rad, 0.0, length(d)) * twinkle * step(0.55, h);
                spark *= m;
                float glowA = saturate(glow * (0.40 + 0.16 * _Hover));
                float sparkA = saturate(spark * (0.50 + 0.30 * _Hover));
                float a = saturate(glowA + sparkA) * _Strength;
                float3 col = lerp(float3(0.94, 0.975, 1.0), float3(1.0, 0.99, 0.95), flow);
                return float4(col * i.color.rgb, a * i.color.a);
            }
            ENDCG
        }
    }
}
