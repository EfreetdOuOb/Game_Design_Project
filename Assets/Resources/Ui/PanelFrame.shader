// 說明框的底（教學小字、干擾說明、懸浮說明、地圖節點框共用）：平塗深棕、深色外框、一圈古銅細線、
// 往右下錯開的實色陰影。用距離場畫，框多大都清楚。需要 UiPanelFrame 傳入像素位置（uv0）和半寬高（uv1）。
Shader "Game/UiPanelFrame"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _FillColor ("Fill", Color) = (0.180, 0.110, 0.078, 0.98)
        _OutlineColor ("Outline", Color) = (0.071, 0.035, 0.031, 1)
        _LineColor ("Bronze Line", Color) = (0.725, 0.514, 0.290, 1)
        _ShadowColor ("Shadow", Color) = (0.031, 0.016, 0.047, 0.6)
        _Radius ("Corner Radius", Float) = 14
        _Outline ("Outline Width", Float) = 5
        _Line ("Line Width", Float) = 2.5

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
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                float2 pos : TEXCOORD0;
                float2 half_size : TEXCOORD1;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 pos : TEXCOORD0;
                float2 half_size : TEXCOORD1;
                float4 world : TEXCOORD2;
            };

            fixed4 _FillColor, _OutlineColor, _LineColor, _ShadowColor;
            float _Radius, _Outline, _Line;
            float4 _ClipRect;

            v2f vert(appdata v)
            {
                v2f o;
                o.world = v.vertex;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.pos = v.pos;
                o.half_size = v.half_size;
                return o;
            }

            // 圓角矩形的距離：裡面是負的
            float roundBox(float2 p, float2 halfSize, float radius)
            {
                float2 q = abs(p) - halfSize + radius;
                return length(max(q, 0)) + min(max(q.x, q.y), 0) - radius;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float d = roundBox(i.pos, i.half_size, _Radius);
                float aa = max(fwidth(d), 0.001);

                // 由外往內：深色外框、古銅線、底色
                fixed4 col = lerp(_FillColor, _LineColor, smoothstep(-_Outline - _Line - aa, -_Outline - _Line, d));
                col = lerp(col, _OutlineColor, smoothstep(-_Outline - aa, -_Outline, d));

                // 實色陰影：往右下錯開
                float shadowDistance = roundBox(i.pos - float2(7, -8), i.half_size, _Radius);
                fixed4 shadow = _ShadowColor;
                shadow.a *= 1 - smoothstep(-aa * 0.5, aa * 0.5, shadowDistance);

                float outside = smoothstep(-aa * 0.5, aa * 0.5, d);
                col = lerp(col, shadow, outside);
                col.a *= i.color.a;

                #ifdef UNITY_UI_CLIP_RECT
                col.a *= UnityGet2DClipping(i.world.xy, _ClipRect);
                #endif

                return col;
            }
            ENDCG
        }
    }
}
