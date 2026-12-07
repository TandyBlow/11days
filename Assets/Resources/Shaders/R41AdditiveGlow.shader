// R41: additive soft light pool for window and fire spill.
Shader "R41/AdditiveGlow"
{
    Properties
    {
        _MainTex ("Glow", 2D) = "white" {}
        _Color ("Color", Color) = (1.0, 0.72, 0.38, 1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        ZWrite Off
        ZTest Always
        Cull Off
        Blend SrcAlpha One
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            sampler2D _MainTex;
            fixed4 _Color;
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
                // SrcAlpha One applies alpha once; premultiplying here squared it
                fixed4 c = tex2D(_MainTex, i.uv) * _Color * i.color;
                return c;
            }
            ENDCG
        }
    }
    FallBack Off
}
