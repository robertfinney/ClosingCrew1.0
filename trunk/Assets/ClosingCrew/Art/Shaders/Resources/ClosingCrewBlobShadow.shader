// Soft contact shadow under characters, enemies and customers (Style Guide Agent item t). Sprites can't cast
// real-time shadows, so each one gets a soft ellipse that darkens the ground beneath it (multiply blend).
// On the Mobile tier there is no SSAO, so PostFx.cs sets the global _ClosingCrewBlobBoost and the contact shadows get
// deeper to stand in for it (Juice pass 2, A42).
Shader "ClosingCrew/BlobShadow"
{
    Properties
    {
        _MainTex ("Shape", 2D) = "white" {}
        _Strength ("Strength", Range(0, 1)) = 0.75 // A42: 0.6 -> 0.75 (BlobShadow.cs sets 0.82 on the shared material)
        _Tint ("Shadow tint", Color) = (0.12, 0.1, 0.14, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "BlobShadow"
            Tags { "LightMode" = "UniversalForward" }
            Blend DstColor Zero
            ZWrite Off
            ZTest LEqual
            Offset -1, -1
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float _Strength;
                half4 _Tint;
            CBUFFER_END
            float _ClosingCrewBlobBoost; // global: 0 on PC (unset), PostFx.MobileBlobBoost on the Mobile tier

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half a = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).a * saturate(_Strength * (1.0 + _ClosingCrewBlobBoost));
                return half4(lerp(half3(1, 1, 1), _Tint.rgb, a), 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
