// 只露出圖片裡某個圓角矩形內的部分（事件圖自帶白框，只要框裡面的畫）。
// 範圍和半徑用原圖的像素，原點在左上角。
Shader "Game/UiRoundedCrop"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _TextureSize ("Texture Size (px)", Vector) = (1920, 1080, 0, 0)
        _Crop ("Crop left, top, right, bottom (px)", Vector) = (783, 139, 1318, 949)
        _Radius ("Corner Radius (px)", Float) = 68

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" "PreviewType" = "Plane" }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            sampler2D _MainTex;
            float4 _TextureSize;
            float4 _Crop;
            float _Radius;

            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 p = float2(i.uv.x, 1.0 - i.uv.y) * _TextureSize.xy;
                float2 center = (_Crop.xy + _Crop.zw) * 0.5;
                float2 half_size = (_Crop.zw - _Crop.xy) * 0.5;
                float2 q = abs(p - center) - half_size + _Radius;
                float distance = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - _Radius;

                fixed4 color = tex2D(_MainTex, i.uv) * i.color;
                color.a *= saturate(0.5 - distance / max(fwidth(distance), 0.0001));
                return color;
            }
            ENDCG
        }
    }
}
