// The ink-edge pass (Juice pass 2, finding A1): a Darkest Dungeon ink contour on every opaque shape (shelves, walls,
// poles, cars, props), drawn by InkEdgeFeature.cs as one full-screen triangle straight onto the camera colour, before
// the transparent queue. Sprite characters, enemies, customers, loot, VFX, the mist and the UI all draw after it, so
// they keep their own hand-drawn ink and are never double-outlined.
//
// It reads only depth (and the depth-normals texture on PC) and writes ink with alpha, so it needs no copy of the
// colour buffer. Five loads in a cross at +-_InkOffset pixels:
//   silhouettes  any neighbour more than _InkDepthThreshold metres further away than the centre (or nearer)
//   creases      PC: 1 - dot(normal, neighbour normal) above _InkNormalThreshold
//                Mobile (_INK_DEPTH_ONLY): the second difference of depth, divided by the sample span in metres, above
//                _InkCreaseThreshold. It is exactly 0 on any flat plane (orthographic depth is linear), so floors and
//                shelf tops stay clean and only real folds get ink.
// Coplanar voxel faces share a normal and a depth plane, so the per-voxel tile grid gets no ink: the contour is on the
// shape, not on every cube.
//
// _INK_ONE_PX (Mobile, round 2 R4): a symmetric cross lights the pixels on both sides of an edge, so even a 1 px offset
// draws a 2 px line. In this mode the offset is fixed at 1 px and each edge lights one pixel only:
//   silhouettes  only the nearer side of the jump (a neighbour is further away), so the line sits on the shape's rim
//   creases      depth only: two more loads (c - 2 px on each axis). A 3-tap second difference is non-zero in both
//                pixels beside a fold, so a pixel counts only if the window one pixel back is still flat; windows
//                that hold a silhouette jump are left to the silhouette test. 7 depth loads in all (5 before).
//                With normals: forward neighbours only (+x, +y).
Shader "Hidden/ClosingCrew/InkEdge"
{
    Properties
    {
        _InkColor ("Ink", Color) = (0.0824, 0.0667, 0.0471, 1) // #15110C
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "InkEdge"
            ZTest Always
            ZWrite Off
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag
            #pragma multi_compile_local_fragment _ _INK_DEPTH_ONLY
            #pragma multi_compile_local_fragment _ _INK_ONE_PX
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #if !defined(_INK_DEPTH_ONLY)
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"
            #endif

            half4 _InkColor;
            float4 _InkParams;   // x = offset (px), y = depth threshold (m), z = normal threshold, w = crease threshold
            float4 _InkTarget;   // xy = target size (px), z = metres per pixel at the camera, w = unused

            // Eye-space depth for perspective and orthographic cameras (the game camera is orthographic). Same maths as
            // ClosingCrewMist.shader.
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

            float DepthAt(int2 p)
            {
                p = clamp(p, int2(0, 0), int2(_InkTarget.xy) - 1);
                return EyeDepth(LoadSceneDepth(uint2(p)));
            }

            half4 frag(Varyings input) : SV_Target
            {
                int2 c = int2(input.positionCS.xy);
                #if defined(_INK_ONE_PX)
                int o = 1;
                #else
                int o = max(1, (int)_InkParams.x);
                #endif
                int2 dx = int2(o, 0);
                int2 dy = int2(0, o);

                float dc = DepthAt(c);
                float dl = DepthAt(c - dx);
                float dr = DepthAt(c + dx);
                float dd = DepthAt(c - dy);
                float du = DepthAt(c + dy);

                #if defined(_INK_ONE_PX)
                // Silhouette, nearer side only: 1 px on the shape's rim.
                float jump = max(max(dl - dc, dr - dc), max(dd - dc, du - dc));
                #else
                // Silhouette: a depth jump across the cross (split over both sides, so the line is 2 x offset wide).
                float jump = max(max(abs(dl - dc), abs(dr - dc)), max(abs(dd - dc), abs(du - dc)));
                #endif
                float edge = saturate((jump - _InkParams.y) / (_InkParams.y * 0.5));

                // The far plane (nothing drawn) has no surface, so only the silhouette test applies there.
                float farPlane = _ProjectionParams.z * 0.999;
                if (dc < farPlane)
                {
                #if defined(_INK_DEPTH_ONLY)
                    float span = max(1e-5, o * _InkTarget.z);
                    float crease = _InkParams.w;
                    // Skip an axis whose sample was clamped at the screen edge: the clamp bends a sloped floor's depth
                    // and would draw a false line along the border.
                    int2 size = int2(_InkTarget.xy);
                  #if defined(_INK_ONE_PX)
                    float dll = DepthAt(c - 2 * dx);
                    float ddd = DepthAt(c - 2 * dy);
                    float t = _InkParams.y;
                    float inX = (c.x - 2 >= 0 && c.x + 1 < size.x && abs(dl - dc) < t && abs(dr - dc) < t && abs(dll - dl) < t) ? 1.0 : 0.0;
                    float inY = (c.y - 2 >= 0 && c.y + 1 < size.y && abs(dd - dc) < t && abs(du - dc) < t && abs(ddd - dd) < t) ? 1.0 : 0.0;
                    float foldX = saturate((abs(dl + dr - 2.0 * dc) / span - crease) / (crease * 0.5));
                    float foldY = saturate((abs(dd + du - 2.0 * dc) / span - crease) / (crease * 0.5));
                    float backX = saturate((abs(dll + dc - 2.0 * dl) / span - crease) / (crease * 0.5));
                    float backY = saturate((abs(ddd + dc - 2.0 * dd) / span - crease) / (crease * 0.5));
                    edge = max(edge, max(inX * foldX * (1.0 - backX), inY * foldY * (1.0 - backY)));
                  #else
                    float inX = (c.x - o >= 0 && c.x + o < size.x) ? 1.0 : 0.0;
                    float inY = (c.y - o >= 0 && c.y + o < size.y) ? 1.0 : 0.0;
                    float fold = max(inX * abs(dl + dr - 2.0 * dc), inY * abs(dd + du - 2.0 * dc)) / span;
                    edge = max(edge, saturate((fold - crease) / (crease * 0.5)));
                  #endif
                #else
                    float3 nc = LoadSceneNormals(uint2(c));
                    float3 nr = LoadSceneNormals(uint2(clamp(c + dx, int2(0, 0), int2(_InkTarget.xy) - 1)));
                    float3 nu = LoadSceneNormals(uint2(clamp(c + dy, int2(0, 0), int2(_InkTarget.xy) - 1)));
                    float bend = 0.0;
                    if (dr < farPlane) bend = max(bend, 1.0 - dot(nc, nr));
                    if (du < farPlane) bend = max(bend, 1.0 - dot(nc, nu));
                  #if !defined(_INK_ONE_PX)
                    float3 nl = LoadSceneNormals(uint2(clamp(c - dx, int2(0, 0), int2(_InkTarget.xy) - 1)));
                    float3 nd = LoadSceneNormals(uint2(clamp(c - dy, int2(0, 0), int2(_InkTarget.xy) - 1)));
                    if (dl < farPlane) bend = max(bend, 1.0 - dot(nc, nl));
                    if (dd < farPlane) bend = max(bend, 1.0 - dot(nc, nd));
                  #endif
                    edge = max(edge, saturate((bend - _InkParams.z) / (_InkParams.z * 0.5)));
                #endif
                }

                return half4(_InkColor.rgb, _InkColor.a * edge);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
