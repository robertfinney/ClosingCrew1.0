// Alpha-blended unlit particles (2D fire flipbook, embers). Texture x vertex colour; works with the Particle
// System's texture-sheet animation. Used instead of URP's particle shaders, so it always ships in builds.
Shader "ClosingCrew/ParticleAlpha"
{
    Properties
    {
        _MainTex ("Sprite sheet", 2D) = "white" {}
        _Boost ("HDR boost (for bloom)", Range(1, 4)) = 1.6
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float _Boost;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv) * i.color;
                // Bright (flame core) pixels go above 1 so bloom picks them up; ink lines stay dark.
                half lum = max(c.r, max(c.g, c.b));
                c.rgb *= lerp(1.0, _Boost, saturate((lum - 0.6) * 2.5));
                return c;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
