// 教學高亮：整片壓暗，挖掉幾個圓角矩形（圓形＝圓角拉到一半寬），洞外緣一圈細亮金框。
// uv0 放的是畫布的本地座標。
Shader "Ui/TutorialMask"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _RimColor ("Rim", Color) = (1, 0.761, 0.102, 1)
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Cull Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            #define MAX_HOLES 16

            float4 _Holes[MAX_HOLES];   // xy 中心、zw 半寬高
            float _Radii[MAX_HOLES];
            int _HoleCount;
            float _Dim;
            float _RimWidth;
            fixed4 _RimColor;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 local : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.local = v.uv;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float d = 100000;
                for (int h = 0; h < _HoleCount; h++)
                {
                    float radius = _Radii[h];
                    float2 q = abs(i.local - _Holes[h].xy) - _Holes[h].zw + radius;
                    float sd = length(max(q, 0)) + min(max(q.x, q.y), 0) - radius;
                    d = min(d, sd);
                }

                float aa = max(fwidth(i.local.x), 0.5);
                float outside = saturate(d / aa + 0.5);
                float rim = outside * (1 - saturate((d - _RimWidth) / aa + 0.5));
                fixed4 dim = fixed4(0.02, 0.012, 0.03, _Dim * outside);
                return lerp(dim, fixed4(_RimColor.rgb, 1), _HoleCount > 0 ? rim * step(0.001, _Dim) : 0);
            }
            ENDCG
        }
    }
}
