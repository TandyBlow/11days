Shader "Prologue/Fill" {
    Properties {
        _MainTex ("CG", 2D) = "white" {}
        _Aspect ("Canvas aspect", Float) = 1.77778
        _Dim ("Dim", Float) = 1
    }
    SubShader {
        Tags { "Queue"="Background" "RenderType"="Opaque" }
        Cull Off ZWrite Off ZTest Always
        Pass {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            struct v2f { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; float4 color:COLOR; };
            sampler2D _MainTex;
            float _Aspect, _Dim;
            v2f vert(appdata_full v) {
                v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord.xy; o.color = v.color; return o;
            }
            float4 frag(v2f i) : SV_Target {
                float T = 1672.0 / 941.0;
                float2 sc = float2(max(1.0, T / _Aspect), max(1.0, _Aspect / T));
                float2 uv = 0.5 + (i.uv - 0.5) * sc;
                float2 px = float2(1.0 / 1672.0, 1.0 / 941.0) * 10.0;
                float3 c = tex2D(_MainTex, uv).rgb * 0.20;
                c += tex2D(_MainTex, uv + float2(px.x, 0)).rgb * 0.10;
                c += tex2D(_MainTex, uv - float2(px.x, 0)).rgb * 0.10;
                c += tex2D(_MainTex, uv + float2(0, px.y)).rgb * 0.10;
                c += tex2D(_MainTex, uv - float2(0, px.y)).rgb * 0.10;
                c += tex2D(_MainTex, uv + px).rgb * 0.06;
                c += tex2D(_MainTex, uv - px).rgb * 0.06;
                c += tex2D(_MainTex, uv + float2(px.x, -px.y)).rgb * 0.06;
                c += tex2D(_MainTex, uv + float2(-px.x, px.y)).rgb * 0.06;
                float2 px2 = px * 2.0;
                c += tex2D(_MainTex, uv + float2(px2.x, 0)).rgb * 0.04;
                c += tex2D(_MainTex, uv - float2(px2.x, 0)).rgb * 0.04;
                c += tex2D(_MainTex, uv + float2(0, px2.y)).rgb * 0.04;
                c += tex2D(_MainTex, uv - float2(0, px2.y)).rgb * 0.04;
                float g = dot(c, float3(0.3, 0.59, 0.11));
                c = lerp(c, float3(g, g, g), 0.35);
                c = lerp(c, float3(0.03, 0.06, 0.12), 0.35);
                c *= _Dim;
                float vig = saturate(1.0 - length((i.uv - 0.5) * float2(1.1, 1.3)) * 1.15);
                c *= 0.55 + 0.45 * smoothstep(0.0, 0.7, vig);
                return float4(c * i.color.rgb, 1.0);
            }
            ENDCG
        }
    }
}
