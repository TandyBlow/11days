Shader "Waterline/Title"
{
    Properties
    {
        _MainTex ("Title", 2D) = "white" {}
        _Fade ("Fade", Range(0,1)) = 1
        _Tint ("Tint", Color) = (1,1,1,1)
        _DeepColor ("Deep Color", Color) = (0.030, 0.175, 0.455, 1)
        _DeepAmount ("Deep Amount", Range(0,1)) = 0.86
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend One OneMinusSrcAlpha
        Cull Off Lighting Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _Fade;
            float4 _Tint;
            float4 _DeepColor;
            float _DeepAmount;
            float _WTime;
            sampler2D _WLBackdrop;
            float _WLReady;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 screenPos : TEXCOORD1;
            };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord;
                o.screenPos = ComputeScreenPos(o.pos);
                return o;
            }

            fixed4 SampleBg(float2 uv)
            {
                return tex2D(_WLBackdrop, uv);
            }

            fixed4 frag (v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv);
                float2 suv = i.screenPos.xy / max(1e-5, i.screenPos.w);
                float3 bg = float3(0.74, 0.80, 0.86);
                if (_WLReady > 0.5)
                {
                    float2 px = float2(1.0 / 960.0, 1.0 / 540.0);
                    bg = SampleBg(suv).rgb * 0.40
                       + (SampleBg(suv + float2(px.x, 0)).rgb + SampleBg(suv - float2(px.x, 0)).rgb
                        + SampleBg(suv + float2(0, px.y)).rgb + SampleBg(suv - float2(0, px.y)).rgb) * 0.15;
                }
                float lum = dot(bg, float3(0.2126, 0.7152, 0.0722));
                // 亮云处把笔画内部压向深蓝；普通蓝色处保留原浅蓝缎带
                float k = smoothstep(0.46, 0.86, lum);
                float texL = saturate((dot(c.rgb, float3(0.30, 0.55, 0.15)) - 0.30) / 0.60);
                float3 deep = _DeepColor.rgb * (0.78 + 0.42 * texL);
                float3 rgb = lerp(c.rgb, deep, k * _DeepAmount) * saturate(c.a);

                // 削弱加色辉光：只留很轻的流光
                float band = frac((i.uv.x * 0.85 + i.uv.y * 0.45) - _WTime * 0.045);
                float sheen = 1.0 - smoothstep(0.0, 0.06, abs(band - 0.5));
                rgb += c.rgb * sheen * 0.06 + c.a * sheen * 0.025 * float3(0.70, 0.90, 1.0);
                rgb *= _Tint.rgb * _Fade;
                float a = c.a * _Tint.a * _Fade;
                return float4(rgb, a);
            }
            ENDCG
        }
    }
}
