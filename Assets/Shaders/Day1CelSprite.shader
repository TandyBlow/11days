Shader "Day1/CelSprite"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _OutlineColor ("Outline Color", Color) = (0.20,0.13,0.10,1)
        _OutlineWidth ("Outline Width (texels)", Range(0,8)) = 2.5
        _RimColor ("Rim Color", Color) = (1.0,0.90,0.70,1)
        _RimStrength ("Rim Strength", Range(0,1)) = 0.35
        _ShadowTint ("Shadow Tint", Color) = (0.82,0.90,1.05,1)
        _HighlightTint ("Highlight Tint", Color) = (1.08,1.02,0.92,1)
        _Bands ("Light Bands", Range(1,5)) = 3
        _ToneMix ("Tone Mix", Range(0,1)) = 0.45
        _LightDir ("Light Direction", Vector) = (-0.55,0.75,0,0)
        _BakedShadowAlpha ("Baked Shadow Alpha", Range(0,1)) = 0.6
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

        Cull Off
        Lighting Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            fixed4 _Color;
            fixed4 _OutlineColor;
            float _OutlineWidth;
            fixed4 _RimColor;
            float _RimStrength;
            fixed4 _ShadowTint;
            fixed4 _HighlightTint;
            float _Bands;
            float _ToneMix;
            float4 _LightDir;
            float _BakedShadowAlpha;
            // 全局时段光（DayLighting 写入；未启用时保持材质原参数）
            float4 _DayLightTint;
            float4 _DayLightDir;
            float4 _DayRimColor;
            float _DayRimStrength;
            float _DayLightingOn;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 c = tex2D(_MainTex, i.uv) * i.color;
                if (c.a < 0.02) discard;

                float2 texel = _MainTex_TexelSize.xy * max(0.001, _OutlineWidth);
                float aL = tex2D(_MainTex, i.uv + float2(-texel.x, 0)).a;
                float aR = tex2D(_MainTex, i.uv + float2( texel.x, 0)).a;
                float aD = tex2D(_MainTex, i.uv + float2(0, -texel.y)).a;
                float aU = tex2D(_MainTex, i.uv + float2(0,  texel.y)).a;
                // 斜向也要采样，否则 45° 边缘的轮廓会断成虚线
                float aDL = tex2D(_MainTex, i.uv + float2(-texel.x, -texel.y)).a;
                float aDR = tex2D(_MainTex, i.uv + float2( texel.x, -texel.y)).a;
                float aUL = tex2D(_MainTex, i.uv + float2(-texel.x,  texel.y)).a;
                float aUR = tex2D(_MainTex, i.uv + float2( texel.x,  texel.y)).a;
                float minA = min(min(min(aL, aR), min(aU, aD)), min(min(aDL, aDR), min(aUL, aUR)));

                // 只给不透明主体描边，避免把烘焙的软阴影也描一圈
                float edge = step(0.9, c.a) * (1.0 - step(0.12, minA));

                float lum = dot(c.rgb, float3(0.299, 0.587, 0.114));
                // soften baked ground shadows: dark translucent pixels only
                float shadowMask = (1.0 - step(0.92, c.a)) * step(0.02, c.a) * (1.0 - smoothstep(0.30, 0.55, lum));
                c.a *= lerp(1.0, _BakedShadowAlpha, shadowMask);
                float band = floor(saturate(lum) * _Bands) / max(1.0, _Bands - 1.0);
                float3 grade = lerp(_ShadowTint.rgb, _HighlightTint.rgb, saturate(band));
                c.rgb = lerp(c.rgb, c.rgb * grade, _ToneMix);

                // 顶亮底暗，给平面贴图一点体积
                c.rgb *= lerp(1.0, 0.97, 1.0 - i.uv.y);

                // 时段环境色只乘主体，不碰描边与轮廓光
                if (_DayLightingOn > 0.5)
                {
                    c.rgb *= _DayLightTint.rgb;
                }

                // 轮廓光：方向与强度随时段变化（左上晨光 → 右下夕照）
                float2 lightDir = _DayLightingOn > 0.5 ? _DayLightDir.xy : _LightDir.xy;
                float rimStrength = _DayLightingOn > 0.5 ? _DayRimStrength : _RimStrength;
                float3 rimColor = _DayLightingOn > 0.5 ? _DayRimColor.rgb : _RimColor.rgb;
                float2 ld = normalize(lightDir + float2(0.0001, 0.0001));
                float2 rimUV = i.uv + ld * texel * 2.2;
                float aBack = tex2D(_MainTex, rimUV).a;
                float rim = saturate((1.0 - aBack) * step(0.25, c.a));
                c.rgb += rim * rimColor * rimStrength;

                c.rgb = lerp(c.rgb, _OutlineColor.rgb, edge * 0.88);
                return c;
            }
            ENDCG
        }
    }
    Fallback "Sprites/Default"
}
