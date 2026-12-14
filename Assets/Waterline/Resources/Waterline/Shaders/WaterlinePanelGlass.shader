Shader "Waterline/PanelGlass"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Size ("Size (px)", Vector) = (860, 760, 0, 0)
        _Radius ("Radius (px)", Float) = 46
        _Fill ("Glass Fill", Color) = (0.030, 0.105, 0.185, 1)
        _FillAlpha ("Fill Alpha", Range(0,1)) = 0.72
        _BackdropMix ("Backdrop Mix", Range(0,1)) = 0.55
        _RimColor ("Rim Color", Color) = (0.72, 0.93, 1.0, 1)
        _RimGain ("Rim Gain", Range(0,2)) = 1.0
        _TopGlow ("Top Glow", Range(0,1)) = 0.22
        _Caustic ("Caustic", Range(0,1)) = 0.22
        _SpecGain ("Spec Gain", Range(0,2)) = 1.0
    }
    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
        }
        Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            fixed4 _Color;
            float4 _Size;
            float _Radius;
            fixed4 _Fill;
            float _FillAlpha;
            float _BackdropMix;
            fixed4 _RimColor;
            float _RimGain;
            float _TopGlow;
            float _Caustic;
            float _SpecGain;
            float _WTime;
            sampler2D _WLBackdrop;
            float _WLReady;

            struct appdata_t
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                float4 screenPos : TEXCOORD1;
            };

            v2f vert (appdata_t v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.screenPos = ComputeScreenPos(o.vertex);
                o.uv = v.texcoord;
                o.color = v.color * _Color;
                return o;
            }

            float caustic(float2 uv, float t)
            {
                float2 p = fmod(uv * 6.2831853, 6.2831853) - 250.0;
                float2 i = p;
                float c = 1.0;
                const float inten = 0.005;
                [unroll]
                for (int n = 0; n < 3; n++)
                {
                    float tt = t * (1.0 - (3.5 / float(n + 1)));
                    i = p + float2(cos(tt - i.x) + sin(tt + i.y), sin(tt - i.y) + cos(tt + i.x));
                    c += 1.0 / length(float2(p.x / (sin(i.x + tt) / inten), p.y / (cos(i.y + tt) / inten)));
                }
                c /= 3.0;
                c = 1.17 - pow(c, 1.4);
                return pow(abs(c), 4.0);
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 hs = _Size.xy * 0.5;
                float2 p = (i.uv - 0.5) * _Size.xy;
                float2 q = abs(p) - (hs - _Radius);
                float sd = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - _Radius;
                float aa = max(fwidth(sd) * 0.9, 0.0001);
                float inside = smoothstep(aa, -aa, sd);

                float2 suv = i.screenPos.xy / max(1e-5, i.screenPos.w);
                float2 px = float2(1.0 / 960.0, 1.0 / 540.0) * 1.7;
                float2 nrm2 = p / max(hs.x, hs.y);
                float2 ruv = suv + nrm2 * float2(0.004, 0.003);
                float3 bcol = float3(0.20, 0.32, 0.44);
                if (_WLReady > 0.5)
                {
                    bcol = tex2D(_WLBackdrop, ruv).rgb * 0.28
                         + (tex2D(_WLBackdrop, ruv + float2(px.x, 0)).rgb + tex2D(_WLBackdrop, ruv - float2(px.x, 0)).rgb
                          + tex2D(_WLBackdrop, ruv + float2(0, px.y)).rgb + tex2D(_WLBackdrop, ruv - float2(0, px.y)).rgb) * 0.13;
                    bcol += (tex2D(_WLBackdrop, ruv + float2(px.x, px.y) * 0.6).rgb
                           + tex2D(_WLBackdrop, ruv + float2(-px.x, px.y) * 0.6).rgb
                           + tex2D(_WLBackdrop, ruv + float2(px.x, -px.y) * 0.6).rgb
                           + tex2D(_WLBackdrop, ruv + float2(-px.x, -px.y) * 0.6).rgb) * 0.05;
                }

                // 深蓝玻璃：背景虚化色 + 竖向明暗 + 底部焦散
                float3 col = _Fill.rgb + bcol * _BackdropMix * 0.55;
                float v = i.uv.y;
                col *= lerp(1.14, 0.86, smoothstep(0.0, 1.0, v));
                float bottomMask = pow(saturate(1.0 - v), 2.2);
                float2 cuv = suv * float2(3.2, 2.2) + float2(_WTime * 0.012, _WTime * 0.02);
                float ca = saturate(caustic(cuv, _WTime * 0.5) * 1.3);
                col += float3(0.20, 0.55, 0.72) * ca * _Caustic * (0.25 + 0.75 * bottomMask);

                // 顶部柔光
                float topy = (p.y - hs.y) / max(1.0, hs.y);
                float tg = exp(-pow((topy + 0.92) / 0.10, 2.0)) * exp(-pow(p.x / (hs.x * 0.55), 2.0));
                col += _RimColor.rgb * tg * _TopGlow * 0.35;

                // 共享轮廓的稀疏边光：左上主光、右下弱反光
                float ang = atan2(p.y, p.x);
                float tl = pow(saturate(dot(normalize(p + 1e-4), float2(-0.7071, 0.7071))), 3.0);
                float br = pow(saturate(dot(normalize(p + 1e-4), float2(0.7071, -0.7071))), 4.0);
                float sparse = 0.66 + 0.34 * sin(ang * 4.0 + 0.9);
                float rimCore = exp(-pow(abs(sd + 1.2) / 1.35, 2.0));
                float rimSoft = exp(-pow(abs(sd + 2.6) / 5.5, 2.0));
                float rim = (rimCore * (0.20 + 0.95 * tl + 0.62 * br)
                          + rimSoft * (0.06 + 0.22 * tl + 0.16 * br)) * sparse * _RimGain;

                // 胶囊/卡片共用的两处短高光
                float2 cTL = float2(-hs.x + _Radius * 0.72, hs.y - _Radius * 0.80);
                float2 cBR = float2(hs.x - _Radius * 0.86, -hs.y + _Radius * 0.86);
                float sTL = exp(-pow((p.x - cTL.x) / (_Radius * 0.62), 2.0) - pow((p.y - cTL.y) / 3.2, 2.0));
                float sBR = exp(-pow((p.x - cBR.x) / (_Radius * 0.50), 2.0) - pow((p.y - cBR.y) / 2.8, 2.0));
                float spec = (sTL * 0.55 + sBR * 0.42) * _SpecGain;

                col += _RimColor.rgb * rim * 0.70;
                col += float3(1.0, 1.0, 1.0) * spec * inside * 0.75;

                col *= i.color.rgb;
                float alpha = saturate(inside * _FillAlpha + inside * rim * 0.20 + spec * 0.35) * i.color.a;
                col *= inside * i.color.a;
                return float4(col, alpha);
            }
            ENDCG
        }
    }
}
