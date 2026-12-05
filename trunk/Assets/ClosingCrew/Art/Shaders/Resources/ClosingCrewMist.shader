// The mist (Style Guide Agent items k and l). Drawn on a few stacked horizontal sheets so it reads as a low,
// drifting volume from the isometric camera. Globals set by MistVolume.cs:
//   _MistFade        0..1, the 3 s fade-in from hidden to visible
//   _MistReveal[4]   xyz = a local player's position, w = reveal radius (0 = unused); fog-of-war clearing
//   _MistSoftness    width of the soft reveal edge (metres)
//   _MistClearBox    store interior (minX, minZ, maxX, maxZ), where the mist is thinner ("everything outside")
//   _MistInside      density multiplier inside the store
// The mist is lit: the ambient light and every additional light (street lights, the neon sign, store lights) shine into
// it, so lamps glow through the fog in warm pools, as in the HUD mockup, and an unlit night stays dark and cold.
// MistVolume.ClearFactorAt mirrors the reveal maths here for tests: keep the two in step.
Shader "ClosingCrew/Mist"
{
    Properties
    {
        _Color ("Color", Color) = (0.55, 0.54, 0.5, 1) // #8C8A80 warm grey (Juice pass 2, A4): was cold #9EADB3
        _LightGain ("Light gain", Range(0, 2)) = 0.9 // A4: 0.55 -> 0.9, so sodium lamps make amber halos in the fog
        _AmbientGain ("Ambient gain", Range(0, 6)) = 2.4
        _MoonGain ("Main light gain", Range(0, 4)) = 1.6
        _MistFloor ("Scatter floor", Range(0, 0.5)) = 0.14
        _RimGain ("Reveal rim", Range(0, 1)) = 0.35
        _Density ("Density", Range(0, 1)) = 0.5
        _NoiseTex ("Noise", 2D) = "white" {}
        _Layer ("Layer offset", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+50" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Mist"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Density;
                float4 _NoiseTex_ST;
                float _Layer;
                float _LightGain;
                float _AmbientGain;
                float _MoonGain;
                float _MistFloor;
                float _RimGain;
            CBUFFER_END

            float _MistFade;
            float4 _MistReveal[4];
            float _MistSoftness;
            float4 _MistClearBox;
            float _MistInside;

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 screenPos : TEXCOORD1;
            };

            // Eye-space depth for perspective and orthographic cameras (the game camera is orthographic).
            float EyeDepth(float raw)
            {
                if (unity_OrthoParams.w > 0.5)
                {
                #if UNITY_REVERSED_Z
                    raw = 1.0 - raw;
                #endif
                    return lerp(_ProjectionParams.y, _ProjectionParams.z, raw);
                }
                return LinearEyeDepth(raw, _ZBufferParams);
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.screenPos = ComputeScreenPos(o.positionCS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 xz = i.positionWS.xz;
                float t = _Time.y;
                float n1 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, xz * 0.031 + float2(t * 0.011, t * 0.006) + _Layer * 0.37).r;
                float n2 = SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, xz * 0.083 - float2(t * 0.019, -t * 0.008) + _Layer * 0.71).r;
                float wisps = saturate((n1 * 0.9 + n2 * 0.6 - 0.42) * 1.9) * 0.8 + 0.2; // banks and gaps, never fully empty

                // Fog-of-war: a soft circle around each local player.
                float clear = 1.0;
                float rim = 0.0;
                [unroll] for (int k = 0; k < 4; k++)
                {
                    float r = _MistReveal[k].w;
                    if (r > 0.0)
                    {
                        float d = distance(xz, _MistReveal[k].xz);
                        clear = min(clear, smoothstep(r - _MistSoftness, r + _MistSoftness, d));
                        rim = max(rim, 1.0 - saturate(abs(d - (r + _MistSoftness * 0.6)) / (_MistSoftness * 0.9)));
                    }
                }

                // Thinner inside the store (soft 3 m edge).
                float2 inMin = saturate((xz - _MistClearBox.xy) / 3.0);
                float2 inMax = saturate((_MistClearBox.zw - xz) / 3.0);
                float inside = inMin.x * inMin.y * inMax.x * inMax.y;
                float density = lerp(1.0, _MistInside, inside);

                // Soft where a sheet meets geometry (no hard lines on shelves and walls).
                float2 suv = i.screenPos.xy / i.screenPos.w;
                float sceneEye = EyeDepth(SampleSceneDepth(suv));
                float fragEye = EyeDepth(i.positionCS.z);
                float soft = saturate((sceneEye - fragEye) * 1.6);

                // Light: ambient (dark and cold at night) plus every additional light reaching this point of the mist.
                // Ambient, the moon (main light) and a scatter floor, so the mist reads away from the lamps (evaluation D1).
                half3 light = SampleSH(half3(0, 1, 0)) * _AmbientGain + GetMainLight().color * _MoonGain + _MistFloor;
                light += rim * _RimGain; // a faint bright rim marks the edge of the reveal circle
                #if defined(_ADDITIONAL_LIGHTS) || defined(_FORWARD_PLUS)
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalizedScreenSpaceUV = suv;
                uint pixelLightCount = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light l = GetAdditionalLight(lightIndex, i.positionWS, half4(1, 1, 1, 1));
                    light += l.color * l.distanceAttenuation * _LightGain;
                LIGHT_LOOP_END
                #endif

                float a = saturate(_Color.a * _Density * 1.25 * wisps * clear * density * soft * saturate(_MistFade));
                half3 col = _Color.rgb * (0.8 + n1 * 0.45) * light;
                return half4(col, saturate(a));
            }
            ENDHLSL
        }
    }
    FallBack Off
}
