// 3D 物件的「發亮外框」：把模型放大一點畫純色，但模型本體蓋到的地方不畫（由 RestHoverMask 先做記號），
// 只露出輪廓外圍的一圈。帳篷這種薄殼模型只靠「畫背面」會整塊蓋掉正面，所以要用記號擋。
// 放大和位置由 RestSpotSelectable 處理（以整組物件的中心放大，低面數模型的法線不連續，沿法線擠出會裂開）。
Shader "Game/RestHoverOutline"
{
    Properties
    {
        [HDR] _OutlineColor ("Outline Color", Color) = (1.0, 0.86, 0.45, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+2" }

        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            Stencil
            {
                Ref 1
                Comp NotEqual
            }
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _OutlineColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                return _OutlineColor;
            }
            ENDHLSL
        }
    }
}
