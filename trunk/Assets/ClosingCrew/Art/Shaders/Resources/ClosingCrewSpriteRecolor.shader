// Customers' clean clothes (Style Guide Agent item e). The NPC clothing sprites are dark and muted (shared with the
// hostile mob), so a customer's shirt parts use this unlit sprite shader instead. It remaps each pixel's luminance
// onto a bright, clean tint in three tones: the cloth sits at 70-100 % of the tint whatever its base darkness (Juice2
// A11: it was tint x lum x gain, so a dark base gave about half the tint and shoppers read as the mob), the shadow
// slabs land in between, and the black ink lines and hatching stay near ink. Unlit like URP's Sprite-Unlit-Default,
// which the rest of the rig uses. With _Amount 0 it is a plain unlit sprite (CrewFootRing uses it that way). _Flash
// adds the white hit flash (LEV-22, same term as ClosingCrewSpriteFlash), set per renderer by CharacterRig through a
// MaterialPropertyBlock.
Shader "ClosingCrew/SpriteRecolor"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Tint ("Tint", Color) = (0.6, 0.8, 0.9, 1)
        _Gain ("Luminance gain", Range(1, 6)) = 3.2
        _Amount ("Recolor amount", Range(0, 1)) = 0.9
        _Floor ("Cloth floor (share of the tint)", Range(0, 1)) = 0.7
        _InkLum ("Ink luminance (stays dark)", Range(0, 0.5)) = 0.05
        _ClothLum ("Cloth luminance (full cloth tone)", Range(0, 0.5)) = 0.2
        _InkTone ("Ink tone (share of the tint)", Range(0, 0.5)) = 0.12
        _FlashColor ("Flash colour", Color) = (1, 1, 1, 1)
        _Flash ("Flash amount", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "CanUseSpriteAtlas" = "True" }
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
                half4 _Tint;
                float _Gain;
                float _Amount;
                float _Floor;
                float _InkLum;
                float _ClothLum;
                float _InkTone;
                half4 _FlashColor;
                float _Flash;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                half lum = dot(c.rgb, half3(0.299, 0.587, 0.114));
                half cloth = lerp(_Floor, 1.0, saturate(lum * _Gain));                  // base cloth: 70-100 % of the tint
                half tone = lerp(_InkTone, cloth, smoothstep(_InkLum, _ClothLum, lum)); // ink and slabs stay darker
                half3 clean = _Tint.rgb * tone;
                c.rgb = lerp(c.rgb, clean, _Amount);
                c *= i.color;
                c.rgb = saturate(c.rgb + _Flash * _FlashColor.rgb);
                return c;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
