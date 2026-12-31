// 화산 구덩이 블렌딩 셰이더 (머티리얼 담당, 2026-12-30)
// 정점 색 R = 구덩이 블렌드 비율, G = 구덩이 벽 깊이 (LavaRingFloor 메시, claude/FieldMaterialRequest.md)
// 바깥 층 = 화산 바닥(⑦), 구덩이 층 = 그을린 바위(⑧) + 발광 마스크(⑧, 흰색 = 빛남)
Shader "Claude/VolcanoPitBlend"
{
    Properties
    {
        [Header(Base Layer)]
        [MainTexture] _BaseMap("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1,1,1,1)
        [Normal][NoScaleOffset] _BumpMap("Normal Map", 2D) = "bump" {}
        _BumpScale("Normal Scale", Float) = 0.5
        [NoScaleOffset] _OcclusionMap("Occlusion", 2D) = "white" {}
        _OcclusionStrength("Occlusion Strength", Range(0,1)) = 1
        _Smoothness("Smoothness", Range(0,1)) = 0.1

        [Header(Macro Variation)]
        [NoScaleOffset] _MacroMap("Macro Map (gray 128 = 1)", 2D) = "gray" {}
        _MacroWorldSize("Macro Size (m, world XZ)", Float) = 37
        _MacroStrength("Macro Strength", Range(0,1)) = 0.5

        [Header(Pit Layer (same tiling as Base))]
        [NoScaleOffset] _PitMap("Pit Map", 2D) = "white" {}
        _PitTint("Pit Tint", Color) = (1, 1, 1, 1)
        [Normal][NoScaleOffset] _PitBumpMap("Pit Normal Map", 2D) = "bump" {}
        [NoScaleOffset] _PitOcclusionMap("Pit Occlusion", 2D) = "white" {}
        _PitSmoothness("Pit Smoothness", Range(0,1)) = 0.1
        _PitGapColor("Pit Gap Color (mask white)", Color) = (0.10, 0.05, 0.035, 1)

        [Header(Blend)]
        [NoScaleOffset] _NoiseMap("Blend Noise", 2D) = "gray" {}
        _NoiseTiling("Blend Noise Tiling (60 m = 1)", Float) = 6
        _BlendNoiseStrength("Blend Noise Strength", Range(0,1)) = 0.3
        _BlendStart("Blend Start", Range(0,1)) = 0.05
        _BlendEnd("Blend End", Range(0,1)) = 0.3

        [Header(Lava Glow)]
        [NoScaleOffset] _EmissionMask("Emission Mask (white = glow)", 2D) = "black" {}
        _FlowTiling("Flow Tiling (60 m = 1, keep 6 for wall seams)", Float) = 6
        _FlowSpeed("Flow Speed (xy)", Vector) = (0, -0.02, 0, 0)
        [HDR] _EmissionColor("Emission Color", Color) = (4, 1.2, 0.2, 1)
        _GlowStartDepth("Glow Start Depth (0~1 of 6 m)", Range(0,0.9)) = 0.22
        _EmissionDepthPower("Depth Power", Range(0.2,4)) = 1.5
        _GlowFloor("Bottom Glow", Range(0,1)) = 0.15
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        LOD 300

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _BumpScale;
            half _OcclusionStrength;
            half _Smoothness;
            float _MacroWorldSize;
            half _MacroStrength;
            half4 _PitTint;
            half _PitSmoothness;
            half4 _PitGapColor;
            float _NoiseTiling;
            half _BlendNoiseStrength;
            half _BlendStart;
            half _BlendEnd;
            float _FlowTiling;
            float4 _FlowSpeed;
            half4 _EmissionColor;
            half _GlowStartDepth;
            half _EmissionDepthPower;
            half _GlowFloor;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);      SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);
            TEXTURE2D(_OcclusionMap);
            TEXTURE2D(_MacroMap);
            TEXTURE2D(_PitMap);
            TEXTURE2D(_PitBumpMap);
            TEXTURE2D(_PitOcclusionMap);
            TEXTURE2D(_NoiseMap);
            TEXTURE2D(_EmissionMask);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3  normalWS   : TEXCOORD2;
                half4  tangentWS  : TEXCOORD3;
                half4  color      : TEXCOORD4;
                half   fogFactor  : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs nrm = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                output.positionCS = pos.positionCS;
                output.positionWS = pos.positionWS;
                output.normalWS = nrm.normalWS;
                output.tangentWS = half4(nrm.tangentWS, input.tangentOS.w * GetOddNegativeScale());
                output.uv = input.uv;
                output.color = input.color;
                output.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float2 rawUV = input.uv;                         // 60 m = 1
                float2 uv = TRANSFORM_TEX(rawUV, _BaseMap);

                // 구덩이 블렌드: 정점 색 R + 노이즈로 경계를 흐트러뜨림
                half n = pow(SAMPLE_TEXTURE2D(_NoiseMap, sampler_BaseMap, rawUV * _NoiseTiling).r + 1e-4h, 0.4545h);
                half pit = smoothstep(_BlendStart, _BlendEnd, input.color.r + (n - 0.5h) * 2.0h * _BlendNoiseStrength * saturate(input.color.r * 4.0h));

                // 바깥 층 / 구덩이 층 (같은 UV라 판 모양이 이어진다)
                half3 baseCol = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb * _BaseColor.rgb;
                half mask = SAMPLE_TEXTURE2D(_EmissionMask, sampler_BaseMap, uv).r;
                half3 pitCol = lerp(SAMPLE_TEXTURE2D(_PitMap, sampler_BaseMap, uv).rgb, _PitGapColor.rgb, mask) * _PitTint.rgb;
                half3 albedo = lerp(baseCol, pitCol, pit);
                half macro = SAMPLE_TEXTURE2D(_MacroMap, sampler_BaseMap, input.positionWS.xz / _MacroWorldSize + 0.37).r * 4.5947h;
                albedo *= lerp(1.0h, macro, _MacroStrength);

                half3 nBase = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BaseMap, uv), _BumpScale);
                half3 nPit = UnpackNormalScale(SAMPLE_TEXTURE2D(_PitBumpMap, sampler_BaseMap, uv), _BumpScale);
                half3 normalTS = normalize(lerp(nBase, nPit, pit));
                half aoBase = SAMPLE_TEXTURE2D(_OcclusionMap, sampler_BaseMap, uv).g;
                half aoPit = SAMPLE_TEXTURE2D(_PitOcclusionMap, sampler_BaseMap, uv).g;
                half ao = lerp(1.0h, lerp(aoBase, aoPit, pit), _OcclusionStrength);
                half smoothness = lerp(_Smoothness, _PitSmoothness, pit);

                // 용암 발광: 마스크 × 흐르는 노이즈 × 깊이(G) × 구덩이
                half flow = pow(SAMPLE_TEXTURE2D(_NoiseMap, sampler_BaseMap, rawUV * _FlowTiling + _Time.y * _FlowSpeed.xy).r + 1e-4h, 0.4545h);
                half depth = pow(max(saturate((input.color.g - _GlowStartDepth) / (1.0h - _GlowStartDepth)), 1e-4h), _EmissionDepthPower);
                half glow = (mask * (0.4h + flow * 1.2h) + _GlowFloor * depth) * depth * pit;

                SurfaceData surf = (SurfaceData)0;
                surf.albedo = albedo;
                surf.metallic = 0;
                surf.specular = 0;
                surf.smoothness = smoothness;
                surf.normalTS = normalTS;
                surf.occlusion = ao;
                surf.emission = _EmissionColor.rgb * glow;
                surf.alpha = 1;

                half3 bitangent = input.tangentWS.w * cross(input.normalWS, input.tangentWS.xyz);
                half3x3 tbn = half3x3(input.tangentWS.xyz, bitangent, input.normalWS);

                InputData data = (InputData)0;
                data.positionWS = input.positionWS;
                data.positionCS = input.positionCS;
                data.normalWS = NormalizeNormalPerPixel(TransformTangentToWorld(normalTS, tbn));
                data.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                data.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                data.fogCoord = input.fogFactor;
                data.bakedGI = SampleSH(data.normalWS);
                data.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                data.shadowMask = half4(1, 1, 1, 1);
                data.tangentToWorld = tbn;

                half4 color = UniversalFragmentPBR(data, surf);
                color.rgb = MixFog(color.rgb, data.fogCoord);
                color.a = 1;
                return color;
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vertShadow
            #pragma fragment fragShadow
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; };

            V vertShadow(A input)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 posWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 nWS = TransformObjectToWorldNormal(input.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDir = normalize(_LightPosition - posWS);
            #else
                float3 lightDir = _LightDirection;
            #endif
                float4 cs = TransformWorldToHClip(ApplyShadowBias(posWS, nWS, lightDir));
            #if UNITY_REVERSED_Z
                cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
            #else
                cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                o.positionCS = cs;
                return o;
            }
            half4 fragShadow(V i) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vertDepth
            #pragma fragment fragDepth
            #pragma multi_compile_instancing

            struct A { float4 positionOS : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; };
            V vertDepth(A input) { V o; UNITY_SETUP_INSTANCE_ID(input); o.positionCS = TransformObjectToHClip(input.positionOS.xyz); return o; }
            half fragDepth(V i) : SV_Target { return i.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vertDN
            #pragma fragment fragDN
            #pragma multi_compile_instancing

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 positionCS : SV_POSITION; half3 normalWS : TEXCOORD0; };
            V vertDN(A input) { V o; UNITY_SETUP_INSTANCE_ID(input); o.positionCS = TransformObjectToHClip(input.positionOS.xyz); o.normalWS = TransformObjectToWorldNormal(input.normalOS); return o; }
            half4 fragDN(V i) : SV_Target { return half4(NormalizeNormalPerPixel(i.normalWS), 0); }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
