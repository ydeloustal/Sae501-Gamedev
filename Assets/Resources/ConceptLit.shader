// Rendu éclairé des concepts V2 (maps_V2/scripts/render-*-V2.js), appliqué en jeu.
// Copie du sprite éclairé d'URP 2D (mêmes lumières 2D, mêmes cartes de normales), seule la composition finale change :
//  1. occlusion ambiante : la part ambiante est atténuée près des murs (0,3 → 0,9 sur 9 px d'art), murs ×1,15 ;
//  2. plafond doux de la lumière (1,5 ; 0,62 pour les personnages « plats ») ;
//  3. lumière en 9 paliers tramés (matrice de Bayer 4×4 alignée sur les pixels d'art) : l'aspect pixel art du concept ;
//  4. couleur = albédo × lumière × 1,45, puis la courbe de tons du concept v(1 + 0,12v) / (1 + 0,62v).
// Les variables globales _Concept* sont posées par le jeu (GameManager.SetupConceptLighting).
Shader "MeltOut/Sprite-Lit-Concept"
{
    Properties
    {
        _MainTex("Diffuse", 2D) = "white" {}
        _MaskTex("Mask", 2D) = "white" {}
        _NormalMap("Normal Map", 2D) = "bump" {}
        [Toggle] _Banded("Lumière en paliers (décor) / plate (personnages)", Float) = 1
        [MaterialToggle] _ZWrite("ZWrite", Float) = 0

        [HideInInspector] _Color("Tint", Color) = (1,1,1,1)
        [HideInInspector] _RendererColor("RendererColor", Color) = (1,1,1,1)
        [HideInInspector] _AlphaTex("External Alpha", 2D) = "white" {}
        [HideInInspector] _EnableExternalAlpha("Enable External Alpha", Float) = 0
    }

    SubShader
    {
        Tags {"Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off
        ZWrite [_ZWrite]

        Pass
        {
            Tags { "LightMode" = "Universal2D" }

            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            #pragma vertex LitVertex
            #pragma fragment ConceptFragment

            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/ShapeLightShared.hlsl"

            #pragma multi_compile_instancing
            #pragma multi_compile _ DEBUG_DISPLAY
            #pragma multi_compile _ SKINNED_SPRITE

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color        : COLOR;
                UNITY_SKINNED_VERTEX_INPUTS
            };

            struct Varyings
            {
                COMMON_2D_LIT_OUTPUTS
                half4 color        : COLOR;
                float2 worldXY     : TEXCOORD6;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Lit2DCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Banded;
            CBUFFER_END

            // posées par le jeu
            float4 _ConceptAmbient;     // rgb : lumière ambiante (couleur × intensité de la lumière globale)
            float4 _ConceptAOParams;    // xy : coin bas-gauche de la carte d'occlusion, zw : 1 / taille (0 = pas d'occlusion)
            float  _ConceptArtPixel;    // taille d'un pixel d'art en unités monde
            float  _ConceptExposure;    // 1,45 dans le concept
            TEXTURE2D(_ConceptAO);
            SAMPLER(sampler_ConceptAO);

            static const float Bayer[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };

            Varyings LitVertex(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SKINNED_VERTEX_COMPUTE(input);
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

                Varyings o = CommonLitVertex(input);
                o.color = input.color * _Color * unity_SpriteColor;
                o.worldXY = TransformObjectToWorld(input.positionOS).xy;
                return o;
            }

            half4 ConceptFragment(Varyings input) : SV_Target
            {
                const half4 main = input.color * SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                const half4 mask = SAMPLE_TEXTURE2D(_MaskTex, sampler_MaskTex, input.uv);
                const half3 normalTS = UnpackNormalRGBNoScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, input.uv));

                // lumière seule : on éclaire un albédo blanc
                SurfaceData2D surfaceData;
                InputData2D inputData;
                InitializeSurfaceData(half3(1, 1, 1), main.a, mask, normalTS, surfaceData);
                InitializeInputData(input.uv, input.lightingUV, inputData);
                float3 L = CombinedShapeLightShared(surfaceData, inputData).rgb;

                // 1. occlusion ambiante
                if (_ConceptAOParams.z > 0)
                {
                    float2 aoUV = (input.worldXY - _ConceptAOParams.xy) * _ConceptAOParams.zw;
                    if (all(aoUV >= 0) && all(aoUV <= 1))
                    {
                        float ao = SAMPLE_TEXTURE2D(_ConceptAO, sampler_ConceptAO, aoUV).r * 1.2;
                        L = max(0, L + _ConceptAmbient.rgb * (ao - 1));
                    }
                }

                // 2. plafond doux
                float cap = _Banded > 0.5 ? 1.5 : 0.62;
                float m = max(L.r, max(L.g, L.b));
                if (m > cap * 0.6)
                {
                    L *= (cap * 0.6 + cap * 0.4 * (1 - exp(-(m - cap * 0.6) / (cap * 0.4)))) / m;
                    m = max(L.r, max(L.g, L.b));
                }

                // 3. paliers tramés, alignés sur les pixels d'art
                if (_Banded > 0.5)
                {
                    int2 p = (int2)floor(input.worldXY / max(_ConceptArtPixel, 1e-4));
                    float b = (Bayer[(p.y & 3) * 4 + (p.x & 3)] + 0.5) / 16;
                    float mm = max(m, 1e-4), l = sqrt(mm);
                    float ql = floor(l * 9 + b * 0.8 + 0.1) / 9;
                    L *= ql * ql / mm;
                }

                // 4. composition et courbe de tons
                float3 v = main.rgb * L * (_ConceptExposure > 0 ? _ConceptExposure : 1.45);
                float3 o = saturate(v * (1 + v * 0.12) / (1 + v * 0.62));
                return half4(o, main.a);
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "NormalsRendering"}

            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            #pragma vertex NormalsRenderingVertex
            #pragma fragment ConceptNormalsFragment

            #pragma multi_compile_instancing
            #pragma multi_compile _ SKINNED_SPRITE

            struct Attributes
            {
                COMMON_2D_NORMALS_INPUTS
                float4 color        : COLOR;
                UNITY_SKINNED_VERTEX_INPUTS
            };

            struct Varyings
            {
                COMMON_2D_NORMALS_OUTPUTS
                half4   color           : COLOR;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Normals2DCommon.hlsl"

            CBUFFER_START( UnityPerMaterial )
                half4 _Color;
                half _Banded;
            CBUFFER_END

            Varyings NormalsRenderingVertex(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SKINNED_VERTEX_COMPUTE(input);
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

                Varyings o = CommonNormalsVertex(input);
                o.color = input.color * _Color * unity_SpriteColor;
                return o;
            }

            // cartes de normales codées en RVB simple (identique sur toutes les plateformes, WebGL compris)
            half4 ConceptNormalsFragment(Varyings input) : SV_Target
            {
                const half4 mainTex = input.color * SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                const half3 normalTS = UnpackNormalRGBNoScale(SAMPLE_TEXTURE2D(_NormalMap, sampler_NormalMap, input.uv));
                return NormalsRenderingShared(mainTex, normalTS, input.tangentWS.xyz, input.bitangentWS.xyz, input.normalWS.xyz);
            }
            ENDHLSL
        }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" "Queue"="Transparent" "RenderType"="Transparent"}

            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            #pragma vertex UnlitVertex
            #pragma fragment UnlitFragment

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
                UNITY_SKINNED_VERTEX_INPUTS
            };

            struct Varyings
            {
                COMMON_2D_OUTPUTS
                half4 color : COLOR;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/2DCommon.hlsl"

            #pragma multi_compile_instancing
            #pragma multi_compile _ DEBUG_DISPLAY SKINNED_SPRITE

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Banded;
            CBUFFER_END

            Varyings UnlitVertex(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SKINNED_VERTEX_COMPUTE(input);
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

                Varyings o = CommonUnlitVertex(input);
                o.color = input.color *_Color * unity_SpriteColor;
                return o;
            }

            half4 UnlitFragment(Varyings input) : SV_Target
            {
                return CommonUnlitFragment(input, input.color);
            }
            ENDHLSL
        }
    }
}
