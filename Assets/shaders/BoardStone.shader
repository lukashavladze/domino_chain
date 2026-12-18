Shader "Domino/BoardStone"
{
    Properties
    {
        [HideInInspector] _MidnightAtlas ("Atlas", Float) = 0
        _BaseMap ("Emerald", 2D) = "white" {}
        _BaseColor ("Stone tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float _MidnightAtlas;
                half4 _BaseColor;
            CBUFFER_END
            struct Input
            {
                float3 pos : POSITION;
                float3 normal : NORMAL;
                float2 uv : TEXCOORD0;
                float2 falloff : TEXCOORD1;
                float2 profile : TEXCOORD4;
            };
            struct Output
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float2 falloff : TEXCOORD1;
                float2 profile : TEXCOORD4;
                half3 normal : TEXCOORD2;
                float3 world : TEXCOORD3;
            };
            Output vert(Input v)
            {
                Output o;
                v.pos.xz += v.falloff*1.9;
                o.world = TransformObjectToWorld(v.pos);
                // The lamp in the upper left of the desk stays fixed during orbit.
                float3 eye=TransformWorldToView(o.world);
                eye.xy += float2(.62,-.32)*length(v.falloff);
                o.pos=mul(UNITY_MATRIX_P,float4(eye,1));
                o.profile=v.profile;
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.uv = v.uv;
                o.falloff = v.falloff;
                return o;
            }
            half4 frag(Output i) : SV_Target
            {
                if (i.profile.y > .5)
                {
                    half d=saturate(length(i.falloff));
                    half contact=.48*exp2(-d*13);
                    half cast=.64*(1-smoothstep(.015,.96,d));
                    return half4(.00035,.00042,.0008,saturate(contact+cast));
                }
                // Mirror a central crop of the stone to omit its decorative border.
                float2 uv = .21 + .58 * abs(frac(i.uv * .5) * 2 - 1);
                half3 stone = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb;
                if (_MidnightAtlas > .5)
                {
                    half veins = saturate((stone.g-.13)*2);
                    stone = lerp((_MidnightAtlas > 1.5 ? half3(.16,.018,.065) : half3(.018,.065,.17)),half3(.74,.53,.22),veins);
                }
                Light key = GetMainLight();
                half3 n = normalize(i.normal);
                half3 v = GetWorldSpaceNormalizeViewDir(i.world);
                half facing = saturate(dot(n, key.direction));
                half sky = saturate(n.y);
                half glint = pow(saturate(dot(n, normalize(key.direction + v))), 48);
                half3 color = stone * _BaseColor.rgb * (.10 + sky * .86 + facing * .18);
                color += half3(.004,.021,.016) * (.35 + sky);
                color += key.color * glint * .06;
                float2 screenUV=GetNormalizedScreenSpaceUV(i.pos);
                float lamp=saturate(1.1-screenUV.x*.91-screenUV.y*.44);
                float3 eyeN=mul((float3x3)UNITY_MATRIX_V,n);
                float depth=saturate(i.profile.x);
                float bounce=saturate(.52-.53*eyeN.x);
                half3 edgeColor=lerp(half3(.026,.009,.004),half3(.008,.015,.038),saturate(_MidnightAtlas));
                half3 side=edgeColor*(.36+1.1*bounce)+stone*.026;
                side*=.19+.81*(1-smoothstep(.48,1,depth));
                side+=half3(.126,.067,.018)*bounce*lamp*exp2(-abs(depth-.12)*18);
                color=lerp(color*(.72+.52*lamp),side,saturate(depth*9));
                color+=half3(.078,.032,.006)*lamp*lamp*sky;
                return half4(color,1);
            }
            ENDHLSL
        }
    }
}
