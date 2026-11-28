Shader "4CORE/Pixel Ramp"
{
    // Pixel art in the PIXELFX style. The texture stores a palette index (R, 0..1) and alpha (A);
    // the tint picks an 8-step ramp the way the PIXELFX palettes do: near-black, the tint itself at
    // index 4, then up to near-white. Existing _BaseColor / _Color property blocks keep working.
    Properties
    {
        [MainTexture] _MainTex ("Shade Map (R = palette index, A = alpha)", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _Steps ("Palette Steps", Float) = 8
        _BaseIndex ("Tint Position In Ramp", Range(0.1, 0.9)) = 0.5714
        _Shadow ("Darkest Shade", Range(0, 1)) = 0.1
        // HDR multiplier: above 1 the output exceeds white so the Bloom post-process catches it.
        _Glow ("HDR Glow", Float) = 1
        // Alpha blend by default; glows use SrcAlpha / One so they add light.
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Source Blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Destination Blend", Float) = 10
        [HideInInspector] _Color ("Tint (legacy alias)", Color) = (1, 1, 1, 1)
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
            "CanUseSpriteAtlas" = "True"
        }

        Pass
        {
            Name "PixelRamp"
            // The project uses URP's 2D Renderer, which draws this unlit pass.
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend [_SrcBlend] [_DstBlend]
            ZTest Always
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_point_repeat);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _BaseColor;
                half _Steps;
                half _BaseIndex;
                half _Shadow;
                half _Glow;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionHCS = TransformObjectToHClip(input.positionOS);
                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                output.color = input.color;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half4 shade = SAMPLE_TEXTURE2D(_MainTex, sampler_point_repeat, input.uv);
                half4 tint = _BaseColor * input.color;
                half steps = max(2.0h, _Steps) - 1.0h;
                half t = floor(saturate(shade.r) * steps + 0.5h) / steps;

                // Build the ramp in display (sRGB) space so the steps match the PIXELFX palettes.
                half3 color = LinearToSRGB(saturate(tint.rgb));
                half peak = max(color.r, max(color.g, color.b));
                half3 dark = color * _Shadow;
                // Bright tints climb to white; dark tints (a broken core) stay dim at the top.
                half3 high = lerp(color, half3(1.0h, 1.0h, 1.0h), saturate(peak * 1.1h));
                half3 ramp = t < _BaseIndex
                    ? lerp(dark, color, t / _BaseIndex)
                    : lerp(color, high, (t - _BaseIndex) / (1.0h - _BaseIndex));
                return half4(SRGBToLinear(ramp) * _Glow, shade.a * tint.a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
