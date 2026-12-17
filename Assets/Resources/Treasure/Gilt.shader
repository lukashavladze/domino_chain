Shader "Domino/TreasureGilt"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct V { float4 pos:POSITION; float3 normal:NORMAL; float4 color:COLOR; };
            struct F { float4 pos:SV_POSITION; float3 n:TEXCOORD0; float3 p:TEXCOORD1; float4 color:COLOR; };
            F vert(V i)
            {
                F o;
                o.pos=TransformObjectToHClip(i.pos.xyz);
                o.n=TransformObjectToWorldNormal(i.normal);
                o.p=i.pos.xyz;
                o.color=i.color;
                return o;
            }
            half4 frag(F i):SV_Target
            {
                float3 n=normalize(i.n);
                float3 key=normalize(float3(-.55,.85,-.7));
                float3 tint=i.color.rgb;
                float spec=pow(saturate(dot(n,normalize(key+float3(0,.24,-1)))),24);
                float edge=pow(1-abs(dot(n,normalize(float3(0,.24,-1)))),3);
                float3 lit=tint*(.36+.85*saturate(dot(n,key)));
                if(i.color.a<.2)
                {
                    float grain=i.p.y*72+sin(i.p.x*4+i.p.z*5)*1.6+sin(i.p.x*11+i.p.y*8)*.45;
                    lit*=.93+.13*sin(grain)+.09*sin(grain*2.35);
                }
                else
                {
                    float stripe=pow(saturate(cos(i.p.x*4+i.p.y*1.5+i.p.z*2)),10);
                    lit+=float3(1,.8,.42)*(spec*.84+stripe*.21+edge*.24);
                }
                return half4(lit,1);
            }
            ENDHLSL
        }
    }
}
