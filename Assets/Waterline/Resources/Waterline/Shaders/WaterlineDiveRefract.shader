Shader "Hidden/Waterline/DiveRefract"
{
    Properties
    {
        _MainTex ("Source", 2D) = "white" {}
        _Strength ("Strength", Range(0,1)) = 0
        _TintColor ("Tint Color", Color) = (0.01, 0.03, 0.05, 1)
    }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float _Strength;
            float _WTime;
            fixed4 _TintColor;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            v2f vert (appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float t = _WTime;
                float2 uv = i.uv;
                float2 c = uv - 0.5;
                // 上掠水纹：横向波纹向上滚动 + 中心扩散环
                float band1 = sin(uv.y * 26.0 - t * 13.0 + sin(uv.x * 8.0 + t * 3.1) * 1.4);
                float band2 = sin(uv.y * 12.0 - t * 7.5 + uv.x * 5.0 + 0.6);
                float2 off = float2(band1 * 0.55 + band2 * 0.35 + sin(uv.y * 17.0 - t * 9.0) * 0.35,
                                    band1 * 0.62 + band2 * 0.22);
                float rad = length(c * float2(1.0, 1.35));
                float ring = sin(rad * 26.0 - t * 11.0) * exp(-rad * 2.4);
                off += normalize(c + 1e-5) * ring * 0.55;
                off *= float2(0.0105, 0.0150) * _Strength * (0.45 + 0.55 * smoothstep(0.05, 0.75, uv.y));

                float2 base = uv + off;
                float2 split = off * 0.55;
                float3 col;
                col.r = tex2D(_MainTex, base + split).r;
                col.g = tex2D(_MainTex, base).g;
                col.b = tex2D(_MainTex, base - split).b;
                col += _TintColor.rgb * _Strength * (0.4 + 0.6 * uv.y);
                return float4(col, 1.0);
            }
            ENDCG
        }
    }
}
