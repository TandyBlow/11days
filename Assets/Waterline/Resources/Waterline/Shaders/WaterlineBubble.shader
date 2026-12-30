Shader "Waterline/Bubble"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Grow ("Grow", Range(0,1)) = 0
        _Burst ("Burst", Range(0,1)) = 0
        _Aspect ("Aspect", Float) = 4
        _PadX ("Quad Pad X", Float) = 1
        _PadY ("Quad Pad Y", Float) = 1
        _Seed ("Seed", Float) = 0
        _Rim ("Rim", Range(0,2)) = 1
        _Fill ("Fill", Range(0,1)) = 0.05
        _Refract ("Refract", Range(0,2)) = 1

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        _ClipRect ("Clip Rect", Vector) = (-32767,-32767,32767,32767)
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }
    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata_t
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 texcoord : TEXCOORD0;
                float4 screenPos : TEXCOORD1;
                float4 centerPos : TEXCOORD2;
                float4 worldPosition : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            fixed4 _Color;
            float4 _ClipRect;
            float _Grow;
            float _Burst;
            float _Aspect;
            float _PadX;
            float _PadY;
            float _Seed;
            float _Rim;
            float _Fill;
            float _Refract;
            float _WTime;
            sampler2D _WLBackdrop;
            float _WLReady;

            v2f vert (appdata_t v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.worldPosition = v.vertex;
                o.vertex = UnityObjectToClipPos(o.worldPosition);
                o.screenPos = ComputeScreenPos(o.vertex);
                o.centerPos = ComputeScreenPos(UnityObjectToClipPos(float4(0, 0, 0, 1)));
                o.texcoord = v.texcoord;
                o.color = v.color * _Color;
                return o;
            }

            float sdSeg (float2 p, float2 a, float2 b, float r)
            {
                float2 pa = p - a;
                float2 ba = b - a;
                float h = saturate(dot(pa, ba) / dot(ba, ba));
                return length(pa - ba * h) - r;
            }

            float smin (float a, float b, float k)
            {
                float h = saturate(0.5 + 0.5 * (b - a) / k);
                return lerp(b, a, h) - k * h * (1.0 - h);
            }

            float map (float2 p, float g, float br)
            {
                float t = _WTime;
                float spread = max(0.18, _Aspect * 0.5 - 0.55);
                float xs[5] = { -0.90, -0.45, 0.0, 0.45, 0.90 };
                float ys[5] = { 0.020, -0.028, 0.032, -0.022, 0.018 };
                float rs[5] = { 0.330, 0.395, 0.440, 0.410, 0.335 };

                float d = 1e4;
                float k = lerp(0.01, 0.22, g);
                [unroll]
                for (int n = 0; n < 5; n++)
                {
                    float2 c = float2(lerp(0.0, xs[n] * spread, g), lerp(0.0, ys[n], g));
                    float r = lerp(0.05 + 0.006 * n, rs[n], g);
                    r *= 1.0 + 0.014 * sin(t * 0.21 + n * 1.7 + _Seed);
                    d = smin(d, sdSeg(p, c - float2(r * 0.55, 0.0), c + float2(r * 0.55, 0.0), r), k);
                }

                [unroll]
                for (int j = 0; j < 3; j++)
                {
                    float side = j < 2 ? -1.0 : 1.0;
                    float2 c = float2(side * spread * (1.10 + 0.10 * j), 0.10 + 0.05 * j) * g;
                    float r = lerp(0.070, 0.045, g);
                    d = smin(d, length(p - c) - r, k * 0.55);
                }

                float wav = sin(p.x * 3.1 + _Seed + t * 0.17) * 0.014
                          + sin(p.x * 6.3 - t * 0.23 + _Seed) * 0.006
                          + sign(p.y) * sin(p.x * 2.2 + _Seed * 1.7 + t * 0.13) * 0.008;
                d += wav * smoothstep(0.10, 0.80, g);

                float ang = atan2(p.y, p.x);
                float wob = sin(ang * 2.0 + _Seed) * 0.022
                          + sin(ang * 4.0 - t * 0.22 + _Seed * 1.3) * 0.010;
                d += wob * smoothstep(0.05, 0.70, g);
                d -= br * 0.06;
                return d;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float t = _WTime;
                float g = _Grow;
                float br = _Burst;
                // 四边形比泡泡形状四周多留一圈透明边，避免描边/光晕/侧边水滴被裁切
                float2 p = (i.texcoord - 0.5) * float2(_Aspect * _PadX, _PadY);
                float spread = max(0.18, _Aspect * 0.5 - 0.55);

                float d = map(p, g, br);
                float e = 0.004;
                float2 n = normalize(float2(
                    map(p + float2(e, 0), g, br) - map(p - float2(e, 0), g, br),
                    map(p + float2(0, e), g, br) - map(p - float2(0, e), g, br)) + 1e-5);

                float inside = smoothstep(0.030, -0.115, d);
                float surface = smoothstep(0.012, -0.045, d);
                float edge = saturate(1.0 - abs(d) / 0.120);
                float vis = smoothstep(0.015, 0.16, g);
                float silhouette = smoothstep(0.020, -0.050, d);
                float body = inside * vis;

                float2 suv = i.screenPos.xy / max(1e-5, i.screenPos.w);
                float2 center = i.centerPos.xy / max(1e-5, i.centerPos.w);

                // 内部轻微放大 + 边缘法线折射；只采样背景层，不采文字
                float2 refr = suv - (suv - center) * (0.050 * surface);
                float2 bend = n * (0.0050 * edge * surface) * _Refract;
                float2 chroma = n * (0.0015 * edge * surface) * _Refract;
                float3 bg;
                if (_WLReady > 0.5)
                {
                    bg.r = tex2D(_WLBackdrop, refr + bend + chroma).r;
                    bg.g = tex2D(_WLBackdrop, refr + bend).g;
                    bg.b = tex2D(_WLBackdrop, refr + bend - chroma).b;
                }
                else
                {
                    bg = float3(0.55, 0.78, 0.94);
                }

                bg *= float3(0.98, 1.0, 1.02);
                bg += float3(0.010, 0.030, 0.050) * surface;

                float ang = atan2(p.y, p.x);
                float topness = saturate(0.5 + p.y * 2.2);
                float topDir = smoothstep(-0.10, 0.45, p.y);
                float sideFade = 1.0 - 0.55 * smoothstep(0.72, 1.0, abs(p.x) / (_Aspect * 0.5));
                float rimW = 0.055 + 0.020 * sin(ang * 2.1 + _Seed + t * 0.10);
                float rimCore = exp(-pow(abs(d) / 0.020, 2.0));
                float rimBand = exp(-pow(abs(d) / rimW, 2.0));
                float lobes = 0.35 + 0.65 * smoothstep(-0.30, 0.50,
                    sin(p.x * 1.55 + _Seed * 1.9 + t * 0.07));
                float rim = (rimCore * 0.90 + rimBand * 0.40) * vis * sideFade * lobes;
                rim *= (0.06 + 0.94 * topDir);
                float innerGlow = exp(-pow((d + 0.060) / 0.060, 2.0)) * vis * (0.10 + 0.12 * topness);
                float cloud = exp(-pow((p.y - 0.26) / 0.20, 2.0)) * inside * vis * 0.05;

                float arcA = exp(-pow((p.x + spread * 0.55) / 0.34, 2.0))
                           * (1.0 - smoothstep(0.0, 0.035, abs(d + 0.002)));
                float arcB = exp(-pow((p.x - spread * 0.42) / 0.32, 2.0))
                           * (1.0 - smoothstep(0.0, 0.020, abs(d - 0.004))) * 0.32;

                float2 s1 = float2(-spread * 0.52, 0.27) * g;
                float2 s2 = float2(spread * 0.22, 0.20) * g;
                float2 s3 = float2(spread * 0.40, -0.23) * g;
                float2 q1 = (p - s1) / float2(0.28, 0.020);
                float2 q2 = (p - s2) / float2(0.16, 0.016);
                float2 q3 = (p - s3) / float2(0.24, 0.018);
                float spec = (exp(-dot(q1, q1)) * 0.70 + exp(-dot(q2, q2)) * 0.32
                            + exp(-dot(q3, q3)) * 0.12) * vis * silhouette;

                // 右下短反光：沿下缘的一段弧光 + 内侧短椭圆反光
                float brLobe = pow(saturate(cos(ang + 0.72)), 5.0) * (1.0 - smoothstep(0.05, 0.42, abs(ang + 0.72)));
                float brArc = exp(-pow(abs(d + 0.006) / 0.016, 2.0)) * brLobe * smoothstep(0.05, 0.75, g);
                float2 s4 = float2(spread * 0.43, -0.300) * g;
                float2 q4 = (p - s4) / float2(0.21, 0.014);
                float brSoft = exp(-dot(q4, q4)) * vis * silhouette;
                float2 s5 = float2(spread * 0.62, -0.205) * g;
                float2 q5 = (p - s5) / float2(0.045, 0.011);
                float brDot = exp(-dot(q5, q5)) * vis * silhouette;

                float3 rgb = bg * body * 0.52;
                rgb += float3(0.28, 0.70, 0.92) * body * (0.045 + 0.025 * topness);
                rgb += float3(0.30, 0.80, 1.0) * innerGlow * 0.70;
                rgb += float3(0.45, 0.85, 1.0) * cloud;
                rgb += float3(0.75, 0.95, 1.0) * rim * _Rim * 0.55;
                rgb += float3(1.0, 1.0, 1.0) * rimCore * vis * sideFade * topDir * 0.30;
                rgb += float3(1.0, 1.0, 1.0) * (arcA * 0.50 + arcB * 0.30) * vis;
                rgb += float3(1.0, 1.0, 1.0) * spec * 0.90;
                rgb += float3(0.86, 0.97, 1.0) * brArc * 0.46;
                rgb += float3(1.0, 1.0, 1.0) * (brSoft * 0.26 + brDot * 0.20);
                rgb += float3(0.55, 0.86, 1.0) * body * _Fill * 0.45;

                float ring = 0.0;
                if (br > 0.001)
                {
                    ring = (1.0 - smoothstep(0.0, 0.020, abs(length(p) - br * 1.30))) * (1.0 - br)
                         * silhouette * vis;
                    rgb += ring * float3(0.80, 0.95, 1.0) * 0.65;
                }

                float alpha = saturate(body * 0.52 + rim * 0.38 + spec * 0.45 + innerGlow * 0.55
                                     + cloud * 0.60 + arcA * 0.30 + arcB * 0.16 + ring * 0.5
                                     + brArc * 0.22 + brSoft * 0.12 + brDot * 0.10);
                alpha *= i.color.a;
                rgb *= i.color.rgb * i.color.a;

                #ifdef UNITY_UI_CLIP_RECT
                float clipRectMask = UnityGet2DClipping(i.worldPosition.xy, _ClipRect);
                alpha *= clipRectMask;
                rgb *= clipRectMask;
                #endif

                #ifdef UNITY_UI_ALPHACLIP
                clip(alpha - 0.001);
                #endif

                return float4(rgb, alpha);
            }
            ENDCG
        }
    }
}
