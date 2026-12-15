Shader "Prologue/Glow" {
    Properties {
        _Color ("Color", Color) = (1, 0.82, 0.45, 1)
        _Size ("Size", Vector) = (180, 180, 0, 0)
        _Radius ("Radius", Float) = 36
        _Pulse ("Pulse", Range(0, 1)) = 0.5
        _Core ("Core", Range(0, 1)) = 0.10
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
            float4 _Color, _Size;
            float _Radius, _Pulse, _Core;
            v2f vert(appdata_full v) {
                v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord.xy; o.color = v.color; return o;
            }
            float4 frag(v2f i) : SV_Target {
                float2 sz = max(_Size.xy, float2(2, 2));
                float rad = min(_Radius, min(sz.x, sz.y) * 0.5);
                float2 p = (i.uv - 0.5) * sz;
                float2 q = abs(p) - sz * 0.5 + rad;
                float d = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - rad;
                float cov = saturate(0.5 - d / 1.5);
                float ring = saturate(1.0 - abs(d + 6.0) / 18.0);
                ring *= ring;
                float alpha = cov * saturate(_Core * (0.7 + 0.5 * _Pulse) + ring * (0.55 + 0.45 * _Pulse));
                float3 col = _Color.rgb * (1.0 + ring * 0.35);
                return float4(col * i.color.rgb, alpha * i.color.a);
            }
            ENDCG
        }
    }
}
