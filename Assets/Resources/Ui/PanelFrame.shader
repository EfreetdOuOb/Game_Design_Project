// 懸浮說明框的底：圓角、深色漸層（中間微亮）、框內邊緣內陰影、古銅金細邊、外側淡陰影。
// 用距離場畫，框多大都清楚。需要 UiPanelFrame 傳入像素位置（uv0）和半寬高（uv1）。
Shader "Game/UiPanelFrame"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _TopColor ("Top", Color) = (0.180, 0.165, 0.152, 0.98)
        _BottomColor ("Bottom", Color) = (0.105, 0.095, 0.090, 0.98)
        _GlowColor ("Center Glow", Color) = (0.235, 0.205, 0.175, 1)
        _BorderTop ("Border Top", Color) = (0.79, 0.61, 0.35, 1)
        _BorderBottom ("Border Bottom", Color) = (0.48, 0.34, 0.19, 1)
        _Radius ("Corner Radius", Float) = 10
        _Border ("Border Width", Float) = 2.5
        _InnerShadow ("Inner Shadow Width", Float) = 10
        _Shadow ("Outer Shadow Width", Float) = 14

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

            fixed4 _TopColor, _BottomColor, _GlowColor, _BorderTop, _BorderBottom;
            float _Radius, _Border, _InnerShadow, _Shadow;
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
                float height = saturate(i.pos.y / i.half_size.y * 0.5 + 0.5);

                // 底色：上亮下暗，中間再微亮
                fixed4 fill = lerp(_BottomColor, _TopColor, height);
                float2 n = i.pos / i.half_size;
                float glow = saturate(1 - dot(n * float2(0.8, 1.0), n * float2(0.8, 1.0)));
                fill.rgb = lerp(fill.rgb, _GlowColor.rgb, glow * 0.65);

                // 內陰影：靠近邊框越暗
                float inner = smoothstep(0, _InnerShadow, -d - _Border);
                fill.rgb *= lerp(0.75, 1.0, inner);

                // 金邊，內外各壓一條暗線讓邊框立起來
                fixed4 border = lerp(_BorderBottom, _BorderTop, height);
                float inBorder = smoothstep(-_Border - aa, -_Border, d);
                float darkLine = smoothstep(-_Border - 1.5 - aa, -_Border - 1.5, d) * (1 - inBorder);
                fill.rgb *= 1 - darkLine * 0.25;
                fixed4 col = lerp(fill, border, inBorder);

                // 外側淡陰影（稍微往下偏）
                float shadowDistance = roundBox(i.pos + float2(0, 4), i.half_size, _Radius);
                float shadow = 0.5 * (1 - smoothstep(-2, _Shadow, shadowDistance));

                float outside = smoothstep(-aa * 0.5, aa * 0.5, d);
                col = lerp(col, fixed4(0, 0, 0, shadow), outside);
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
