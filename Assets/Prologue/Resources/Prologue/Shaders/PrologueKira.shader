Shader "Prologue/Kira" {
    Properties {
        _MainTex ("Kira", 2D) = "white" {}
        _Weights ("Weights RG", 2D) = "black" {}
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
                // 发梢/发流：沿发丝的多频行波
                float hairW = w.r * _Amp;
                float hw1 = sin(uv.y * 34.0 + t * 1.25 + sin(uv.x * 13.0 + t * 0.45) * 1.4);
                float hw2 = sin(uv.x * 21.0 + uv.y * 15.0 - t * 0.85 + 0.8);
                float2 hoff = float2(0.0022 * hw1 + 0.0011 * hw2,
                                     0.0011 * sin(uv.x * 27.0 + t * 1.05) + 0.0006 * hw1) * hairW;
                // 裙摆：较慢的大幅摆动
                float skirtW = w.g * _Amp;
                float sw1 = sin(uv.y * 22.0 - t * 0.8 + uv.x * 7.0);
                float sw2 = sin(uv.y * 36.0 + uv.x * 11.0 + t * 0.55);
                float2 soff = float2(0.0020 * sw1 + 0.0008 * sw2, 0.0007 * sw2) * skirtW;
                float4 c = tex2D(_MainTex, saturate(uv + hoff + soff));
                c *= i.color;
                return c;
            }
            ENDCG
        }
    }
}
