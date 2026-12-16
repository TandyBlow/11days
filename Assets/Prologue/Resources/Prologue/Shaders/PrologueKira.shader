Shader "Prologue/Kira" {
    Properties {
        _MainTex ("Kira", 2D) = "white" {}
        _Weights ("Weights RGB", 2D) = "black" {}
        _PLTime ("Time", Float) = 0
        _Amp ("Amp", Float) = 1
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
            sampler2D _MainTex, _Weights;
            float _PLTime, _Amp;
            v2f vert(appdata_full v) {
                v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord.xy; o.color = v.color; return o;
            }
            float4 frag(v2f i) : SV_Target {
                float2 uv = i.uv;
                float4 w = tex2D(_Weights, uv);
                float t = _PLTime;
                // 发梢/发流：沿发丝的多频行波（避开脸部与手）
                float hairW = w.r * _Amp;
                float hw1 = sin(uv.y * 32.0 + t * 1.15 + sin(uv.x * 12.0 + t * 0.42) * 1.3);
                float hw2 = sin(uv.x * 19.0 + uv.y * 14.0 - t * 0.78 + 0.8);
                float2 hoff = float2(0.0011 * hw1 + 0.00055 * hw2,
                                     0.00075 * sin(uv.x * 25.0 + t * 0.95) + 0.00035 * hw1) * hairW;
                // 裙摆：较慢的轻摆
                float skirtW = w.g * _Amp;
                float sw1 = sin(uv.y * 21.0 - t * 0.75 + uv.x * 6.0);
                float sw2 = sin(uv.y * 34.0 + uv.x * 10.0 + t * 0.52);
                float2 soff = float2(0.0010 * sw1 + 0.0004 * sw2, 0.00045 * sw2) * skirtW;
                // 呼吸：胸肩区域缓慢起伏
                float breathW = w.b * _Amp;
                float2 boff = float2(0.00025 * sin(t * 0.62 + uv.y * 4.0), 0.00105 * sin(t * 1.12)) * breathW;
                float4 c = tex2D(_MainTex, saturate(uv + hoff + soff + boff));
                c *= i.color;
                return c;
            }
            ENDCG
        }
    }
}
