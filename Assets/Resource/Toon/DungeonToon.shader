// 地城卡通材質：硬邊兩階明暗、偏藍的暗部、角色描邊，果凍／水／金屬才有的邊緣光（跟著底色和受光走）；完全沒有高光反射。
// 暖色只來自燈（火把、營火）；環境和暗部是冷藍色。
// 細節貼圖三面投影，模型不需要 UV：R＝底紋（0.5 = 原色），G＝裂痕遮罩（只畫在朝上的面）。
Shader "Game/DungeonToon"
{
    Properties
    {
        [MainTexture] _BaseMap ("Texture", 2D) = "white" {}
        [MainColor] _BaseColor ("Color", Color) = (1, 1, 1, 1)
        [HDR] _EmissionColor ("Emission", Color) = (0, 0, 0, 1)

        [Header(Cel shading)]
        _ShadeColor ("Shade Tint", Color) = (0.50, 0.58, 0.95, 1)
        _Threshold ("Light Threshold", Range(-1, 1)) = 0.1
        _Softness ("Edge Softness", Range(0.001, 0.5)) = 0.03

        [Header(Rim)]
        [HDR] _RimColor ("Rim Color", Color) = (0, 0, 0, 1)
        _RimWidth ("Rim Width", Range(0, 1)) = 0.35

        [Header(Detail)]
        _DetailMap ("Detail (R tone, G crack; linear)", 2D) = "grey" {}
        _DetailStrength ("Detail Strength", Range(0, 2)) = 0
        _CrackStrength ("Floor Crack Strength", Range(0, 1)) = 0
        _Tiling ("Detail Tiling", Float) = 0.08
        [Toggle] _DetailObjectSpace ("Project In Model Space", Float) = 0
        _ObjectScale ("Model Unit Scale", Float) = 100

        [Header(Outline)]
        _OutlineColor ("Outline Color", Color) = (0.05, 0.04, 0.09, 1)
        _OutlineWidth ("Outline Width (pixels at 1080p)", Range(0, 8)) = 2.5
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        TEXTURE2D(_BaseMap);    SAMPLER(sampler_BaseMap);
        TEXTURE2D(_DetailMap);  SAMPLER(sampler_DetailMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _EmissionColor;
            half4 _ShadeColor;
            half4 _RimColor;
            half4 _OutlineColor;
            half _Threshold;
            half _Softness;
            half _RimWidth;
            half _DetailStrength;
            half _CrackStrength;
            float _Tiling;
            float _DetailObjectSpace;
            float _ObjectScale;
            float _OutlineWidth;
        CBUFFER_END
        // 戰鬥中把背景壓暗多少（0＝原樣），由 BattleMoodLight 設定。
        // 背景＝Rendering Layer 1 的模型：只吃場景燈，照角色的近距離燈照不到，角色旁邊才不會有一塊亮
        half _BattleDim;
        #define BACKGROUND_LAYER 2u
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #pragma multi_compile _ _LIGHT_LAYERS

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float3 positionOS : TEXCOORD3;
                float3 normalOS : TEXCOORD4;
                half fog : TEXCOORD5;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionOS = input.positionOS.xyz;
                output.normalOS = input.normalOS;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half Detail(Varyings input)
            {
                bool object = _DetailObjectSpace > 0.5;
                float3 p = (object ? input.positionOS * _ObjectScale : input.positionWS) * _Tiling;
                float3 normal = normalize(object ? input.normalOS : input.normalWS);
                float3 w = pow(abs(normal), 4);
                w /= w.x + w.y + w.z;
                half2 top = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, p.xz).rg;
                half d = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, p.zy).r * w.x
                       + top.r * w.y
                       + SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, p.xy).r * w.z;
                // 裂痕只在地板：牆離鏡頭遠，裂痕會縮成一團黑點，看起來像髒污
                half crack = input.normalWS.y > 0 ? top.g * w.y : 0;
                return max(0, 1 + (d - 0.5) * 2 * _DetailStrength - crack * _CrackStrength);
            }

            // 兩階明暗：亮或暗，中間只有很窄的過渡
            half Band(float3 normal, float3 lightDir)
            {
                return smoothstep(_Threshold - _Softness, _Threshold + _Softness, dot(normal, lightDir));
            }

            half3 FromLight(Light light, float3 normal)
            {
            #ifdef _LIGHT_LAYERS
                if (!IsMatchingLightLayer(light.layerMask, GetMeshRenderingLayer()))
                    return 0;
            #endif
                half atten = light.distanceAttenuation * light.shadowAttenuation;
                return light.color * atten * lerp(0.3, 1.0, Band(normal, light.direction));
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 normal = normalize(input.normalWS);
                float3 viewDir = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb * _BaseColor.rgb * Detail(input);

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = normal;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(inputData.normalizedScreenSpaceUV);

                Light mainLight = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half lit = Band(normal, mainLight.direction) * mainLight.shadowAttenuation;
                half3 light = mainLight.color * mainLight.distanceAttenuation * lerp(_ShadeColor.rgb * 0.35, 1.0, lit);
                light += SampleSH(normal) * ao.indirectAmbientOcclusion;

                #if defined(_ADDITIONAL_LIGHTS)
                uint count = GetAdditionalLightsCount();
                #if USE_CLUSTER_LIGHT_LOOP
                for (uint i = 0; i < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); i++)
                    light += FromLight(GetAdditionalLight(i, input.positionWS, half4(1, 1, 1, 1)), normal);
                #endif
                LIGHT_LOOP_BEGIN(count)
                    light += FromLight(GetAdditionalLight(lightIndex, input.positionWS, half4(1, 1, 1, 1)), normal);
                LIGHT_LOOP_END
                #endif

                half rim = smoothstep(1 - _RimWidth - 0.04, 1 - _RimWidth + 0.04, 1 - saturate(dot(normal, viewDir)));
                half3 color = albedo * light * ao.directAmbientOcclusion * (1 + rim * _RimColor.rgb);
                if (GetMeshRenderingLayer() & BACKGROUND_LAYER)
                    color *= 1 - _BattleDim;
                color += _EmissionColor.rgb;
                color = MixFog(color, input.fog);
                return half4(color, 1);
            }
            ENDHLSL
        }

        // 描邊：把背面沿法線往外推。用不到的材質把這個 pass 關掉。
        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            float4 vert(float4 positionOS : POSITION, float3 normalOS : NORMAL) : SV_POSITION
            {
                float3 positionWS = TransformObjectToWorld(positionOS.xyz);
                // 往後推一點，模型自己會蓋住描邊，只剩外輪廓（主角的模型是雙層殼，不推會整個變黑）
                positionWS -= GetWorldSpaceNormalizeViewDir(positionWS) * 0.15;
                float4 positionCS = TransformWorldToHClip(positionWS);
                float3 normalCS = TransformWorldToHClipDir(TransformObjectToWorldNormal(normalOS));
                float2 offset = normalize(normalCS.xy + 1e-5) * (_OutlineWidth / 1080.0 * 2.0);
                offset.x *= _ScreenParams.y / _ScreenParams.x;
                positionCS.xy += offset * positionCS.w;
                return positionCS;
            }

            half4 frag() : SV_Target
            {
                return _OutlineColor;
            }
            ENDHLSL
        }

        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
