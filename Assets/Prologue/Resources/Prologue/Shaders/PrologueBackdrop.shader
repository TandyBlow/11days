Shader "Prologue/Backdrop" {
    Properties {
        _Backdrop ("Plate", 2D) = "white" {}
        _Mask ("Mask RGB", 2D) = "black" {}
        _PLTime ("Time", Float) = 0
        _Amp ("Amp", Float) = 1
    }
    SubShader {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" }
        Cull Off ZWrite Off ZTest Always
        Pass {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            struct v2f { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float4 color:COLOR; };
            sampler2D _Backdrop, _Mask;
            float _PLTime, _Amp;
            v2f vert(appdata_full v) {
                v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord.xy; o.color = v.color; return o;
            }
            float4 frag(v2f i) : SV_Target {
                float2 uv = i.uv;
                float4 mk = tex2D(_Mask, uv);
                float t = _PLTime;
                float amp = _Amp;
                float2 p = uv * float2(1672.0 / 941.0, 1.0);
                // 云层：多频行波漂移，非整图缩放
                float n1 = sin(p.y * 9.0 + p.x * 4.0 + t * 0.28 + sin(p.x * 5.0 - t * 0.17) * 1.4);
                float n2 = sin(p.x * 7.5 - p.y * 3.5 - t * 0.21 + sin(p.y * 6.0 + t * 0.14) * 1.2);
                float2 coff = float2(0.55 * n1 + 0.45 * n2, 0.35 * n2 + 0.25 * n1) * 0.0038 * mk.r * amp;
                // 海面：细密行波
                float w1 = sin(uv.y * 130.0 + uv.x * 70.0 - t * 1.8);
                float w2 = sin(uv.y * 95.0 - uv.x * 55.0 - t * 1.3 + 1.7);
                float2 soff = float2(0.35 * w2, w1 + 0.5 * w2) * 0.0030 * mk.g * amp;
                float3 col = tex2D(_Backdrop, uv + coff + soff).rgb;
                col *= 1.0 + 0.035 * mk.r * (0.6 * n1 + 0.4 * n2) * amp;
                col *= 1.0 + 0.06 * mk.g * (0.55 * w1 + 0.45 * w2) * amp;
                col += mk.b * 0.055 * (0.6 + 0.4 * sin(t * 0.55 + p.x * 2.2)) * amp * float3(1.0, 0.94, 0.8);
                return float4(col, 1.0);
            }
            ENDCG
        }
    }
}
