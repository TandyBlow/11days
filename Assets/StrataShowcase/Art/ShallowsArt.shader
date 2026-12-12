// Stage-only shallows variant: softer palette, denser water.
Shader "11days/Strata/ShallowsArt"
{
    Properties { _Pigment ("Linear open water", Vector) = (.055,.235,.355,1) }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            float4 _Pigment;
            struct v2f
            {
                float4 vertex : SV_POSITION;
                float4 screen : TEXCOORD0;
                float3 world : TEXCOORD1;
            };
            v2f vert(appdata_base v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.screen = ComputeScreenPos(o.vertex);
                COMPUTE_EYEDEPTH(o.screen.z);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }
            float hash(float2 p)
            {
                float3 a = frac(p.xyx*.1031);
                a += dot(a,a.yzx+33.33);
                return frac((a.x+a.y)*a.z);
            }
            float noise(float2 uv)
            {
                float2 i = floor(uv), f = smoothstep(0,1,frac(uv));
                return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),
                            lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
            }
            half4 frag(v2f i) : SV_Target
            {
                float raw = SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.screen));
                float z = LinearEyeDepth(raw);
                #if defined(UNITY_REVERSED_Z)
                    raw = 1-raw;
                #endif
                float ortho = lerp(_ProjectionParams.y,_ProjectionParams.z,raw);
                float depth = max(0,lerp(z,ortho,unity_OrthoParams.w)-i.screen.z);
                float2 p = i.world.xz;
                float t = _Time.y;
                float n = noise(float2(p.x*.95,p.y*1.4-p.x*.6)+float2(.13,0)*t);
                float detail = noise(float2(p.x*3,p.y*7-p.x*2)+float2(0,-.33)*t);
                float shoal = smoothstep(.02,2.85,depth+.45*n);
                float wash = depth + n*.20 + detail*.095 + .035*sin(t*1.9+n*4);
                float foam = 1-smoothstep(.20,.28,wash);
                foam += (1-smoothstep(.012,.068,abs(wash-.415))) * smoothstep(.19,.65,n);
                float3 c = lerp(float3(.286,.552,.487), _Pigment.rgb,shoal);
                float gust = noise(float2(p.x*.34,p.y*.46-p.x*.19)+float2(.035,0)*t);
                float fleck = noise(float2(p.x*1.4,p.y*8-p.x*3)+float2(.16,.05)*t);
                c *= .56+.41*n+.16*detail+.34*gust;
                c += smoothstep(.78,.965,fleck*.56+gust*.44)*float3(.36,.39,.33);
                c = lerp(c,float3(.085,.258,.392),smoothstep(45,155,length(p)));
                c = lerp(c,float3(.906,.918,.815),saturate(foam));
                #ifdef UNITY_COLORSPACE_GAMMA
                    c = LinearToGammaSpace(c);
                #endif
                return half4(c,saturate(.80+.20*shoal+.18*foam));
            }
            ENDCG
        }
    }
}
