Shader "4CORE/Splash Logo"
{
    Properties
    {
        [MainTexture] _MainTex ("Logo", 2D) = "white" {}
        _Whiten ("White Silhouette", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_linear_clamp);
            CBUFFER_START(UnityPerMaterial)
                half _Whiten;
            CBUFFER_END
            struct Attributes { float3 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionHCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionHCS = TransformObjectToHClip(input.positionOS);
                output.uv = input.uv;
                output.color = input.color;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                half4 pixel = SAMPLE_TEXTURE2D(_MainTex, sampler_linear_clamp, input.uv);
                // Reconstruct a crisp silhouette with a screen-pixel antialiasing fringe.
                half coverage = max(fwidth(pixel.a), 0.0001h);
                pixel.a = saturate((pixel.a - 0.5h) / coverage + 0.5h);
                pixel.rgb = lerp(pixel.rgb * input.color.rgb, half3(1, 1, 1), _Whiten);
                pixel.a *= input.color.a;
                return pixel;
            }
            ENDHLSL
        }
    }
}
