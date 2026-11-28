Shader "4CORE/UI Dot Matrix"
{
    // Draws a UI Image as a grid of square dots locked to the screen, so large panels (the encounter
    // progress backdrop) read as dot art. Colour and alpha come from the Image; fill clipping still works.
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _DotPitch ("Dot Pitch (px at 1080p)", Float) = 12
        _DotSize ("Dot Size (fraction of pitch)", Range(0.1, 1)) = 0.5
        _DotBoost ("Dot Alpha Boost", Float) = 2.5

        [HideInInspector] _StencilComp ("Stencil Comparison", Float) = 8
        [HideInInspector] _Stencil ("Stencil ID", Float) = 0
        [HideInInspector] _StencilOp ("Stencil Operation", Float) = 0
        [HideInInspector] _StencilWriteMask ("Stencil Write Mask", Float) = 255
        [HideInInspector] _StencilReadMask ("Stencil Read Mask", Float) = 255
        [HideInInspector] _ColorMask ("Color Mask", Float) = 15
    }
    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }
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
            #include "UnityUI.cginc"

            fixed4 _Color;
            float _DotPitch;
            float _DotSize;
            float _DotBoost;
            float4 _ClipRect;

            struct appdata_t
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float4 worldPosition : TEXCOORD0;
            };

            v2f vert(appdata_t v)
            {
                v2f o;
                o.worldPosition = v.vertex;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float pitch = max(2.0, round(_DotPitch * _ScreenParams.y / 1080.0));
                float2 cell = frac(i.vertex.xy / pitch);
                float half = _DotSize * 0.5;
                // Square dots centred in each cell, everything else empty.
                float dot = step(abs(cell.x - 0.5), half) * step(abs(cell.y - 0.5), half);
                fixed4 color = i.color;
                color.a = saturate(color.a * _DotBoost) * dot;
                color.a *= UnityGet2DClipping(i.worldPosition.xy, _ClipRect);
                return color;
            }
            ENDCG
        }
    }
}
