// 教學高亮：整片壓暗，挖掉幾個圓角矩形（圓形＝圓角拉到一半寬）。每個洞可以全亮或半亮。
// uv0 放的是畫布的本地座標。
Shader "Ui/TutorialMask"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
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

            #define MAX_HOLES 24

            float4 _Holes[MAX_HOLES];   // xy 中心、zw 半寬高
            float _Radii[MAX_HOLES];
            float _Left[MAX_HOLES];     // 洞裡還剩幾成暗：0 全亮
            int _HoleCount;
            float _Dim;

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
                float aa = max(fwidth(i.local.x), 0.5);
                float keep = 1;
                for (int h = 0; h < _HoleCount; h++)
                {
                    float radius = _Radii[h];
                    float2 q = abs(i.local - _Holes[h].xy) - _Holes[h].zw + radius;
                    float sd = length(max(q, 0)) + min(max(q.x, q.y), 0) - radius;
                    float cover = saturate(0.5 - sd / aa);
                    keep = min(keep, lerp(1, _Left[h], cover));
                }

                return fixed4(0.02, 0.012, 0.03, _Dim * keep);
            }
            ENDCG
        }
    }
}
