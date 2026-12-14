Shader "Waterline/PanelBlur"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _BlurTexel ("Blur Texel", Vector) = (0.0026, 0.0046, 0, 0)
        _TintMul ("Tint Mul", Color) = (0.58, 0.72, 0.88, 1)
        _TintAdd ("Tint Add", Color) = (0.012, 0.040, 0.078, 1)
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
            float4 _BlurTexel;
            fixed4 _TintMul;
            fixed4 _TintAdd;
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

            fixed4 frag (v2f i) : SV_Target
            {
                float2 uv = i.screenPos.xy / max(1e-5, i.screenPos.w);
                float2 px = _BlurTexel.xy;
                float3 col = float3(0.42, 0.55, 0.68);
                if (_WLReady > 0.5)
                {
                    col = tex2D(_WLBackdrop, uv).rgb * 0.18;
                    col += (tex2D(_WLBackdrop, uv + float2(px.x, 0)).rgb
                          + tex2D(_WLBackdrop, uv - float2(px.x, 0)).rgb
                          + tex2D(_WLBackdrop, uv + float2(0, px.y)).rgb
                          + tex2D(_WLBackdrop, uv - float2(0, px.y)).rgb) * 0.10;
                    col += (tex2D(_WLBackdrop, uv + float2(px.x, px.y) * 0.7).rgb
                          + tex2D(_WLBackdrop, uv + float2(-px.x, px.y) * 0.7).rgb
                          + tex2D(_WLBackdrop, uv + float2(px.x, -px.y) * 0.7).rgb
                          + tex2D(_WLBackdrop, uv + float2(-px.x, -px.y) * 0.7).rgb) * 0.055;
                    col += (tex2D(_WLBackdrop, uv + float2(px.x * 1.9, 0)).rgb
                          + tex2D(_WLBackdrop, uv - float2(px.x * 1.9, 0)).rgb
                          + tex2D(_WLBackdrop, uv + float2(0, px.y * 1.9)).rgb
                          + tex2D(_WLBackdrop, uv - float2(0, px.y * 1.9)).rgb) * 0.05;
                }
                col = col * _TintMul.rgb + _TintAdd.rgb;
                return float4(col, i.color.a);
            }
            ENDCG
        }
    }
}
