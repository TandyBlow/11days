Shader "R72/Flood"
{
    Properties
    {
        _MainTex ("Mask RGBA", 2D) = "black" {}
        _Progress ("Progress", Float) = 0
        _Recede ("Recede", Float) = 0
        _Opacity ("Opacity", Float) = 1
        _Grid ("Grid W,H", Vector) = (100,130,0,0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _Progress, _Recede, _Opacity;
            float4 _Grid;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy;
                return o;
            }
            float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = hash(i), b = hash(i + float2(1, 0)), c = hash(i + float2(0, 1)), d = hash(i + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }
            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 m = tex2D(_MainTex, i.uv);
                if (m.a < 0.01) discard;
                float sea = m.g;
                float cls = m.b;
                float arrival = m.r;
                float edge = _Progress - arrival;
                if (edge <= 0.0) discard;
                float wet = smoothstep(0.0, 0.03, edge);
                float2 gp = i.uv * _Grid.xy;
                float t = _Time.y;
                float n1 = noise(gp * 0.22 + float2(0.0, t * 0.06));
                float n2 = noise(gp * 0.75 - float2(t * 0.10, 0.3));
                float flow = n1 * 0.6 + n2 * 0.4;
                float front = saturate(1.0 - abs(edge - 0.022) / 0.035) * (0.55 + 0.45 * n2);
                float road = saturate(1.0 - cls * 2.0);
                float3 landCol = lerp(float3(0.62, 0.028, 0.038), float3(1.02, 0.12, 0.08), flow);
                landCol += float3(0.20, 0.02, 0.015) * road;
                float3 seaCol = lerp(float3(0.58, 0.032, 0.05), float3(1.05, 0.14, 0.095), flow);
                float streak = pow(saturate(sin(gp.x * 0.85 + gp.y * 0.35 + flow * 9.0 + t * 1.7)), 10.0);
                seaCol += float3(0.60, 0.32, 0.26) * streak * 0.42;
                float3 col = lerp(landCol, seaCol, sea);
                col += float3(0.72, 0.16, 0.09) * front * (0.55 + 0.45 * sea);
                float aLand = lerp(0.94, 0.88, road) * (0.82 + 0.18 * smoothstep(0.0, 0.08, edge));
                float aSea = 0.60 + 0.22 * front + 0.12 * streak;
                float a = lerp(aLand, aSea, sea);
                float stain = lerp(0.16, 0.24, sea) * (0.75 + 0.25 * flow);
                float receded = lerp(a, stain, _Recede);
                float3 stainCol = lerp(col * 0.55 + float3(0.07, 0.025, 0.025), col * 0.85, sea);
                col = lerp(col, stainCol, _Recede);
                return fixed4(col, receded * wet * _Opacity);
            }
            ENDCG
        }
    }
}
