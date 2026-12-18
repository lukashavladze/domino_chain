Shader "Custom/RevealCover"
{
    Properties
    {
        [HideInInspector] _DeckMargin ("Clearance", Float) = 0
        [HideInInspector] _MidnightAtlas ("Atlas", Float) = 0
        _BaseMap ("Ground Texture", 2D) = "white" {}
        _RevealMask ("Reveal Mask", 2D) = "black" {}

        _EdgeColor ("Edge Color", Color) = (1.0, 0.55, 0.08, 1.0)
        _EdgeWidth ("Edge Width", Range(0.001, 0.3)) = 0.08
        _EdgeIntensity ("Edge Intensity", Range(0, 5)) = 1.2

        // =========================================
        // FINAL RADIAL REVEAL
        // =========================================

        _FinalRevealActive ("Final Reveal Active", Float) = 0
        _FinalRevealRadius ("Final Reveal Radius", Float) = 0
        _FinalRevealSoftness ("Final Reveal Softness", Float) = 0.025

        // =========================================
        // GREEN WAVE
        // =========================================

        _WaveWidth ("Wave Width", Float) = 0.035
        _WaveColor ("Wave Color", Color) = (0, 1, 0.45, 1)
        _WaveIntensity ("Wave Intensity", Float) = 3
    }


    SubShader
    {
        Tags
        {
            "RenderType"="Opaque"
            "Queue"="Geometry"
            "RenderPipeline"="UniversalPipeline"
        }


        Pass
        {
            ZWrite On
            Cull Back


            HLSLPROGRAM

            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"


            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            TEXTURE2D(_RevealMask);
            SAMPLER(sampler_RevealMask);


            CBUFFER_START(UnityPerMaterial)
                float _DeckMargin;
                float _MidnightAtlas;

                float4 _BaseMap_ST;

                float4 _EdgeColor;
                float _EdgeWidth;
                float _EdgeIntensity;

                float _FinalRevealActive;
                float _FinalRevealRadius;
                float _FinalRevealSoftness;

                float _WaveWidth;
                float4 _WaveColor;
                float _WaveIntensity;

            CBUFFER_END


            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };


            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 world : TEXCOORD1;
                float2 panel : TEXCOORD2;
                float2 uv : TEXCOORD0;
            };


            Varyings vert(Attributes IN)
            {
                Varyings OUT;

                float2 size=10*float2(length(unity_ObjectToWorld._m00_m10_m20),
                                      length(unity_ObjectToWorld._m02_m12_m22));
                float2 expansion=1+2*_DeckMargin/max(.001,size);
                IN.positionOS.xz*=expansion;
                OUT.world=TransformObjectToWorld(IN.positionOS.xyz);
                OUT.positionHCS=TransformWorldToHClip(OUT.world);
                OUT.panel=TRANSFORM_TEX(IN.uv,_BaseMap);
                OUT.uv=(OUT.panel-.5)*expansion+.5;

                return OUT;
            }


            half4 frag(Varyings IN) : SV_Target
            {
                // =========================================
                // NORMAL DOMINO REVEAL MASK
                // =========================================

                float mask =
                    SAMPLE_TEXTURE2D(
                        _RevealMask,
                        sampler_RevealMask,
                        IN.uv
                    ).r;


                // =========================================
                // DISTANCE FROM CENTER
                // =========================================

                float2 center =
                    float2(
                        0.5,
                        0.5
                    );


                float distanceFromCenter =
                    distance(
                        IN.uv,
                        center
                    );


                // =========================================
                // FINAL RADIAL REVEAL
                // =========================================

                float radialReveal =
                    1.0 -
                    smoothstep(
                        _FinalRevealRadius,
                        _FinalRevealRadius +
                        _FinalRevealSoftness,
                        distanceFromCenter
                    );


                radialReveal *=
                    _FinalRevealActive;


                // =========================================
                // GREEN EXPANDING RING
                // =========================================

                float ringDistance =
                    abs(
                        distanceFromCenter -
                        _FinalRevealRadius
                    );


                float wave =
                    1.0 -
                    smoothstep(
                        0.0,
                        _WaveWidth,
                        ringDistance
                    );


                wave *=
                    _FinalRevealActive;


                // =========================================
                // IMPORTANT
                //
                // We keep a small OUTER part of the wave
                // on the cover instead of clipping it away.
                // =========================================

                float outerWave =
                    smoothstep(
                        _FinalRevealRadius,
                        _FinalRevealRadius +
                        _WaveWidth,
                        distanceFromCenter
                    );


                // =========================================
                // COMBINE NORMAL + FINAL REVEAL
                // =========================================

                mask *= step(max(abs(IN.uv.x-.5),abs(IN.uv.y-.5)),.5);
                float reveal =
                    max(
                        mask,
                        radialReveal
                    );


                /*
                 * Normal revealed areas disappear.
                 *
                 * But around the radial boundary we leave
                 * the outside portion of the cover alive,
                 * allowing the green ring to be visible.
                 */

                float shouldClip =
                    reveal;


                clip(
                    0.5 -
                    shouldClip
                );


                // =========================================
                // GROUND COLOR
                // =========================================

                half4 ground =
                    SAMPLE_TEXTURE2D(
                        _BaseMap,
                        sampler_BaseMap,
                        IN.panel
                    );


                // =========================================
                // GREEN WAVE COLOR
                // =========================================

                // Contact shading under the raised frame and a broad
                // satin reflection across the inset, independent of mask UVs.
                float2 panelUV = IN.panel;
                float2 edgeDistance = min(panelUV, 1.0 - panelUV) *
                    float2(length(unity_ObjectToWorld._m00_m10_m20),
                           length(unity_ObjectToWorld._m02_m12_m22)) * 10.0;
                float rim = max(0.0, min(edgeDistance.x, edgeDistance.y));
                float occlusion = 1.0 - 0.48 * exp2(-rim * 10.0)
                                      - 0.26 * exp2(-rim * 2.4);
                float sheen = saturate(1.0 - abs(panelUV.x + panelUV.y * 0.52 - 0.52));
                sheen *= sheen;
                float3 walnut = pow(max(ground.rgb, 0.0001), 1.16)
                              * float3(0.84, 0.72, 0.64);
                ground.rgb = (walnut + float3(.021, .015, .009) * sheen * sheen)
                           * occlusion;

                if (_MidnightAtlas > .5)
                {
                    // Lapis blue stain, brass border and compass inlay in board UVs.
                    float2 p=(panelUV-.5)*float2(1.375,1);
                    float angle=atan2(p.y,p.x+.00001);
                    float dist=length(p);
                    float grain=dot(walnut,float3(.35,.52,.13));
                    float3 blue=float3(.012,.048,.128)+grain*float3(.071,.32,.69);
                    if (_MidnightAtlas > 1.5)
                        blue=float3(.105,.015,.046)+grain*float3(.56,.105,.23);
                    float ring=min(abs(dist-.255),abs(dist-.242));
                    float spoke=abs(sin(4*angle))*dist;
                    float rose=abs(dist-(.048+.164*pow(abs(cos(4*angle)),12)));
                    float tick=abs(sin(48*angle))*dist;
                    float engraving=min(ring,min(rose,spoke+max(0,dist-.242)));
                    if(dist>.224 && dist<.242) engraving=min(engraving,tick*.25);
                    float aa=max(.0006,fwidth(dist));
                    float brass=1-smoothstep(.00065,.00065+aa,engraving);
                    float trim=1-smoothstep(.012,.034,min(abs(rim-.17),abs(rim-.26)));
                    float3 gold=float3(.84,.52,.155);
                    ground.rgb=lerp(blue,gold,max(brass*.41,trim*.9))*occlusion;
                }

                // Match the warm lamp at screen left and cooler window fill.
                float2 deskUV=GetNormalizedScreenSpaceUV(IN.positionHCS);
                float glow=saturate(1-length((deskUV-float2(.01,.04))*float2(.97,.74)));
                if (_MidnightAtlas>.5)
                {
                    ground.rgb*=lerp(float3(.64,.77,.88),float3(1.55,1.18,.94),glow);
                    ground.rgb+=float3(.076,.028,.004)*glow*glow*occlusion;
                }
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    float4 shadowCoord=ComputeScreenPos(TransformWorldToHClip(IN.world));
                #else
                    float4 shadowCoord=TransformWorldToShadowCoord(IN.world);
                #endif
                half visibility=MainLightRealtimeShadow(shadowCoord);
                ground.rgb*=lerp(.49,1.0,visibility);
                ground.rgb +=
                    _WaveColor.rgb *
                    wave *
                    outerWave *
                    _WaveIntensity;


                return ground;
            }


            ENDHLSL
        }
    }
}