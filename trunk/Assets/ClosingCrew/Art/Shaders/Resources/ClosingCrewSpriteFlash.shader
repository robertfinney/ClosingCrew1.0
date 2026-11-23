// The white hit flash (LEV-22, improvement 4). A colour multiply can only darken a sprite, so a red tint alone does
// not read on a dark floor. While a character flashes, CharacterRig swaps its plain sprite parts onto this shader and
// sets _Flash per renderer through a MaterialPropertyBlock. It is URP's Sprite-Unlit-Default (the rig's own material:
// sprite times vertex colour times the renderer colour, same flip, instancing and skinning) with _Flash * _FlashColor
// added before output. Alpha is unchanged, so the silhouette and translucent parts stay as drawn.
Shader "ClosingCrew/SpriteFlash"
{
    Properties
    {
        _MainTex ("Sprite Texture", 2D) = "white" {}
        _FlashColor ("Flash colour", Color) = (1, 1, 1, 1)
        _Flash ("Flash amount", Range(0, 1)) = 0
        [HideInInspector] _Color ("Tint", Color) = (1,1,1,1)
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"

            #pragma vertex FlashVertex
            #pragma fragment FlashFragment

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
                UNITY_SKINNED_VERTEX_INPUTS
            };

            struct Varyings
            {
                COMMON_2D_OUTPUTS
                half4 color : COLOR;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/2DCommon.hlsl"

            #pragma multi_compile_instancing
            #pragma multi_compile _ DEBUG_DISPLAY SKINNED_SPRITE

            // Same layout for every material, so the SRP batcher keeps it.
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _FlashColor;
                float _Flash;
            CBUFFER_END

            Varyings FlashVertex(Attributes input)
            {
                UNITY_SKINNED_VERTEX_COMPUTE(input);
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

                Varyings o = CommonUnlitVertex(input);
                o.color = input.color * _Color * unity_SpriteColor;
                return o;
            }

            half4 FlashFragment(Varyings input) : SV_Target
            {
                half4 c = CommonUnlitFragment(input, input.color);
                c.rgb = saturate(c.rgb + _Flash * _FlashColor.rgb);
                return c;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
