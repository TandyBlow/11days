Shader "Prologue/Panel" {
    Properties {
        _Color ("Fill", Color) = (0.035, 0.065, 0.115, 0.80)
        _RimColor ("Rim", Color) = (1, 0.92, 0.78, 0.45)
        _Size ("Size", Vector) = (600, 200, 0, 0)
        _Radius ("Radius", Float) = 26
        _Highlight ("Highlight", Range(0, 1)) = 0
    }
    SubShader {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off ZTest Always Blend SrcAlpha OneMinusSrcAlpha
        Pass {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            struct v2f { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float4 color:COLOR; };
            float4 _Color, _RimColor, _Size;
            float _Radius, _Highlight;
            v2f vert(appdata_full v) {
                v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord.xy; o.color = v.color; return o;
            }
            float4 frag(v2f i) : SV_Target {
                float2 sz = max(_Size.xy, float2(2, 2));
                float rad = min(_Radius, min(sz.x, sz.y) * 0.5);
                float2 p = (i.uv - 0.5) * sz;
                float2 q = abs(p) - sz * 0.5 + rad;
                float d = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - rad;
                float cov = saturate(0.5 - d / 1.3);
                float3 fill = _Color.rgb * lerp(1.18, 0.86, i.uv.y);
                fill += _Highlight * float3(0.10, 0.08, 0.04);
                float edge = saturate(1.0 - abs(d + 1.4) / 1.9);
                float topGlow = smoothstep(0.55, 1.0, i.uv.y) * 0.10;
                float3 col = fill + _RimColor.rgb * (_RimColor.a + _Highlight * 0.75) * (edge * 1.35 + topGlow * 0.5);
                float a = _Color.a + (1.0 - i.uv.y) * 0.04;
                float alpha = cov * saturate(a + edge * _RimColor.a * 0.5 + topGlow * 0.3 + _Highlight * edge * 0.25);
                return float4(col * i.color.rgb, alpha * i.color.a);
            }
            ENDCG
        }
    }
}
