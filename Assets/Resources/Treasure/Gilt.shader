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
                else if(i.color.a<.75)
                {
                    // Padded velvet lining with recessed diamond seams.
                    float q=atan2(i.p.y,.95+i.p.z);
                    float2 grid=abs(frac(float2(i.p.x+q,i.p.x-q)*1.33)-.5);
                    float tuft=smoothstep(0,.48,min(grid.x,grid.y));
                    lit=tint*(.22+1.35*tuft+.3*edge);
                }
                else
                {
                    float3 R=reflect(normalize(float3(0,-.28,1)),n);
                    float band=R.y+.16*sin(i.p.x*3.4+i.p.y)+.25*R.x;
                    float sky=smoothstep(-.36,.25,band);
                    float streak=pow(saturate(1-abs(band-.14)),16);
                    float trim=pow(saturate(1-abs(band+.5)),22);
                    float facet=.5+.5*cos(i.p.x*7+i.p.y*3+R.x*3);
                    lit=tint*(.23+.85*sky+.18*facet+.32*saturate(dot(n,key)));
                    lit+=float3(1,.87,.54)*(spec*.8+streak*.64+trim*.35+edge*.24);
                    if(tint.g>tint.r)
                        lit=tint*(.35+sky*.4+facet*.9)+half3(.65,1,.94)*(spec+.3*trim+.11*edge);
                }
                return half4(lit,1);
            }
            ENDHLSL
        }
    }
}
