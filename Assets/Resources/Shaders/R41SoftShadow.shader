// R41: multiply-blended blurred sprite silhouette used as a dynamic ground shadow.
Shader "R41/SoftShadow"
{
    Properties
    {
        _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Shadow Color", Color) = (0.30, 0.27, 0.36, 1)
        _Strength ("Strength", Range(0,1)) = 0.30
        _BlurTexels ("Blur (texels)", Float) = 7
        _AlphaCut ("Alpha Cut", Range(0,1)) = 0.08
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        ZWrite Off
        ZTest Always
        Cull Off
        Blend DstColor Zero
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            fixed4 _Color;
            float _Strength;
            float _BlurTexels;
            float _AlphaCut;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 t = _MainTex_TexelSize.xy * _BlurTexels;
                float a = 0;
                a += tex2D(_MainTex, i.uv + float2(-t.x, -t.y)).a;
                a += tex2D(_MainTex, i.uv + float2( 0,   -t.y)).a;
                a += tex2D(_MainTex, i.uv + float2( t.x, -t.y)).a;
                a += tex2D(_MainTex, i.uv + float2(-t.x,  0  )).a;
                a += tex2D(_MainTex, i.uv).a;
                a += tex2D(_MainTex, i.uv + float2( t.x,  0  )).a;
                a += tex2D(_MainTex, i.uv + float2(-t.x,  t.y)).a;
                a += tex2D(_MainTex, i.uv + float2( 0,    t.y)).a;
                a += tex2D(_MainTex, i.uv + float2( t.x,  t.y)).a;
                a /= 9.0;
                a = saturate((a - _AlphaCut) / max(0.001, 1.0 - _AlphaCut));
                a *= _Strength * i.color.a;
                float3 src = lerp(float3(1, 1, 1), _Color.rgb, saturate(a));
                return float4(src, 1);
            }
            ENDCG
        }
    }
    FallBack Off
}
