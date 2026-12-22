// 腳下暗影：貼在地板上的柔邊圓片（FootShadow 元件使用）。
// 場景的主光被牆和天花板擋住、點光沒開影子，角色腳下沒有影子，看起來會像浮在地上。
Shader "Game/FootShadow"
{
    Properties
    {
        _Color ("Color (A = 中心透明度)", Color) = (0.02, 0.02, 0.07, 0.8)
        _FadeStart ("開始淡出的半徑比例", Range(0, 0.99)) = 0.55
    }

    SubShader
    {
        // 排在其他半透明（火焰、特效）前面畫，才不會蓋住它們
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-100" }

        Pass
        {
            Name "FootShadow"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _FadeStart;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                // 中心 0、圓的邊緣 1（圓片拉成橢圓時跟著拉）
                float radius = length(input.uv - 0.5) * 2.0;
                half alpha = _Color.a * (1.0 - smoothstep(_FadeStart, 1.0, radius));
                return half4(_Color.rgb, alpha);
            }
            ENDHLSL
        }
    }
}
