Shader "Stix Games/GrassFallbackURP"
{
	Properties
	{
		_TextureAtlas ("Albedo (RGB)", 2D) = "white" {}
		_SpecularSmooth ("Specular (RGB) Smoothness (A)", 2D) = "black" {}
		_Depth ("Depth", 2D) = "white" {}
		_Normal ("Normal", 2D) = "bump" {}
		_Subsurface("Subsurface Scattering", Range(0, 1)) = 0.0
		_WindParams("Wind WaveStrength(X), WaveSpeed(Y), RippleStrength(Z), RippleSpeed(W)", Vector) = (0.3, 1.2, 0.15, 1.3)
		_WindRotation("Wind Rotation", Range(0, 6.28318530718)) = 0
		_SoftnessFactor("SoftnessFactor", Float) = 1
		_Cutoff("Cutoff", Range(0, 1)) = 0.2
		_AtlasSize("Texture Atlas Size", Int) = 0
		_AtlasOffset("Padding to prevent color leakage", Range(0, 0.5)) = 0.01
		_InstanceAtlasIndices("Atlas Index for Instanced Rendering", Vector) = (0,0,0,0)
		_InstancePosSmoothing("Center Position and Smoothing for Instanced Rendering", Vector) = (0,0,0,0)

		_WindWobble("Wind Wobble", Range(0, 2)) = 0.5

		_FinalAlphaCutoff("Internal alpha cutoff", Float) = 0.5
	}
	SubShader
	{
		Tags
		{
			"RenderType" = "Opaque"
			"RenderPipeline" = "UniversalPipeline"
			"Queue" = "AlphaTest"
			"UniversalMaterialType" = "Lit"
		}

		HLSLINCLUDE
		#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

		CBUFFER_START(UnityPerMaterial)
			float4 _TextureAtlas_ST;
			half4 _WindParams;
			half _WindRotation;
			half _Cutoff;
			half _SoftnessFactor;
			half _WindWobble;
			half _Subsurface;
			float _AtlasSize;
			float _AtlasOffset;
		CBUFFER_END

		TEXTURE2D(_TextureAtlas);
		SAMPLER(sampler_TextureAtlas);
		TEXTURE2D(_SpecularSmooth);
		SAMPLER(sampler_SpecularSmooth);
		TEXTURE2D(_Depth);
		SAMPLER(sampler_Depth);
		TEXTURE2D(_Normal);
		SAMPLER(sampler_Normal);

		#ifdef GRASS_RENDERTEXTURE_INTERACTION
			TEXTURE2D(_GrassRenderTextureInteraction);
			SAMPLER(sampler_GrassRenderTextureInteraction);
			TEXTURE2D(_GrassRenderTextureBurn);
			SAMPLER(sampler_GrassRenderTextureBurn);
			float4 _GrassRenderTextureArea;
		#endif

		#if defined(UNITY_INSTANCING_ENABLED) || defined(UNITY_PROCEDURAL_INSTANCING_ENABLED) || defined(UNITY_STEREO_INSTANCING_ENABLED)
			#define GRASS_USE_INSTANCING
		#endif

		UNITY_INSTANCING_BUFFER_START(InstancedProps)
			UNITY_DEFINE_INSTANCED_PROP(float4, _InstanceAtlasIndices)
			UNITY_DEFINE_INSTANCED_PROP(float4, _InstancePosSmoothing)
		UNITY_INSTANCING_BUFFER_END(InstancedProps)

		#include "GrassWind.hlsl"

		// Decode float from RGBA (same as Unity's built-in)
		inline float DecodeFloatRGBA(float4 enc)
		{
			float4 kDecodeDot = float4(1.0, 1/255.0, 1/65025.0, 1/16581375.0);
			return dot(enc, kDecodeDot);
		}

		struct Attributes
		{
			float4 positionOS   : POSITION;
			float3 normalOS     : NORMAL;
			float4 tangentOS    : TANGENT;
			float4 texcoord     : TEXCOORD0;
			float2 texcoord1    : TEXCOORD1;
			float2 texcoord2    : TEXCOORD2;
			float4 color        : COLOR;
			UNITY_VERTEX_INPUT_INSTANCE_ID
		};

		struct Varyings
		{
			float4 positionCS               : SV_POSITION;
			float4 uv                       : TEXCOORD0; // xy: atlas uv, zw: unused
			float4 indices                  : TEXCOORD1; // atlas indices
			float3 positionWS               : TEXCOORD2;
			float3 normalWS                 : TEXCOORD3;
			float4 tangentWS                : TEXCOORD4;
			float4 color                    : TEXCOORD5;
			float3 burnColor                : TEXCOORD6;
			#if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
				float4 shadowCoord          : TEXCOORD7;
			#endif
			float  smoothing                : TEXCOORD8;
			UNITY_VERTEX_INPUT_INSTANCE_ID
			UNITY_VERTEX_OUTPUT_STEREO
		};

		Varyings VertexPass(Attributes input)
		{
			Varyings output = (Varyings)0;

			UNITY_SETUP_INSTANCE_ID(input);
			UNITY_TRANSFER_INSTANCE_ID(input, output);
			UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

			// Calculate smoothing for instancing
			float3 originalPos;
			float smoothing;

			#if defined(GRASS_USE_INSTANCING)
				originalPos = UNITY_ACCESS_INSTANCED_PROP(InstancedProps, _InstancePosSmoothing).xyz;
				originalPos.y = input.color.y;
				smoothing = UNITY_ACCESS_INSTANCED_PROP(InstancedProps, _InstancePosSmoothing).w;
				#if defined(SMOOTH_HEIGHT)
					input.positionOS.y *= smoothing;
				#endif
				#if defined(SMOOTH_WIDTH)
					input.positionOS.xz *= smoothing;
				#endif
			#else
				originalPos = input.color.xyz;
				smoothing = input.color.a;
			#endif

			output.smoothing = smoothing;

			// Calculate interaction
			half3 interaction;
			half4 burnFactor;

			#if defined(GRASS_RENDERTEXTURE_INTERACTION)
				float2 coords = (originalPos.xz - _GrassRenderTextureArea.xy) / _GrassRenderTextureArea.zw;
				half4 interactionTexture = SAMPLE_TEXTURE2D_LOD(_GrassRenderTextureInteraction, sampler_GrassRenderTextureInteraction, coords, 0);
				interaction = normalize(interactionTexture.rgb * 2 - float3(1, 1, 1));
				burnFactor = SAMPLE_TEXTURE2D_LOD(_GrassRenderTextureBurn, sampler_GrassRenderTextureBurn, coords, 0);
			#else
				interaction = half3(0, 0, 1);
				burnFactor = half4(1, 1, 1, 1);
			#endif

			// Apply burn
			output.burnColor = burnFactor.rgb;
			input.positionOS.y *= burnFactor.a;

			// Calculations for wind and interaction
			half2 windDir = wind(originalPos, _WindRotation);
			half segment = originalPos.y;
			half sqrSegment = segment * segment;

			// Wind wobble
			#if defined(GRASS_USE_INSTANCING)
				float2 offset = float2(0, 0);
			#else
				float2 offset = mul(unity_WorldToObject, float4(originalPos, 1)).xz;
			#endif

			input.positionOS.xz -= offset;

			#if defined(GRASS_RENDERTEXTURE_INTERACTION)
				float interactionHeight = pow(interaction.z, 2);
				input.positionOS.xz *= 1 + segment * length(windDir.xy) * interactionHeight * _WindWobble;
			#else
				input.positionOS.xz *= 1 + segment * length(windDir.xy) * _WindWobble;
			#endif

			input.positionOS.xz += offset;

			float3 pos = TransformObjectToWorld(input.positionOS.xyz);

			// Apply interaction
			#if defined(GRASS_RENDERTEXTURE_INTERACTION)
				pos.xz += (windDir.xy * interactionHeight + interaction.xy) * sqrSegment * _SoftnessFactor;
				pos.y -= length(windDir.xy + interaction.xy) * sqrSegment * 0.5f * _SoftnessFactor;
				pos.y *= max(interactionHeight, 0.01);
			#else
				pos.xz += windDir.xy * sqrSegment * _SoftnessFactor;
				pos.y -= length(windDir) * sqrSegment * 0.5f * _SoftnessFactor;
			#endif

			// Use original grass height, to prevent vertices at the floor from moving
			input.positionOS.xyz = TransformWorldToObject(pos);

			// Discard the triangle if it's burned away
			if (burnFactor.a < 0.1f)
			{
				input.positionOS = float4(0, 0, 0, 0);
			}

			// Transform to clip space
			VertexPositionInputs vertexInput = GetVertexPositionInputs(input.positionOS.xyz);
			VertexNormalInputs normalInput = GetVertexNormalInputs(input.normalOS, input.tangentOS);

			output.positionCS = vertexInput.positionCS;
			output.positionWS = vertexInput.positionWS;
			output.normalWS = normalInput.normalWS;
			output.tangentWS = float4(normalInput.tangentWS, input.tangentOS.w);

			output.uv.xy = input.texcoord.xy;
			output.color = input.color;

			#if defined(GRASS_USE_INSTANCING)
				output.indices = UNITY_ACCESS_INSTANCED_PROP(InstancedProps, _InstanceAtlasIndices);
			#else
				output.indices = float4(input.texcoord1, input.texcoord2);
			#endif

			#if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
				output.shadowCoord = GetShadowCoord(vertexInput);
			#endif

			return output;
		}

		void CalculateAtlasData(Varyings input, out half4 albedo, out half4 specSmooth, out half3 normalTS)
		{
			float atlasSize = max(_AtlasSize, 1);
			float size = 1.0 / atlasSize;

			// Apply the color leakage preventing offset
			float2 atlasOffset = float2(_AtlasOffset, _AtlasOffset);
			float sizeOffset = 1 - 2 * _AtlasOffset;

			float4 indices = input.indices;

			// Calculate texture coordinates for each grass type
			float index0 = round(indices.x);
			float2 texCoord0 = (atlasOffset + float2(fmod(index0, atlasSize), floor(index0 / atlasSize)) + input.uv.xy * sizeOffset) * size;
			float index1 = round(indices.y);
			float2 texCoord1 = (atlasOffset + float2(fmod(index1, atlasSize), floor(index1 / atlasSize)) + input.uv.xy * sizeOffset) * size;
			float index2 = round(indices.z);
			float2 texCoord2 = (atlasOffset + float2(fmod(index2, atlasSize), floor(index2 / atlasSize)) + input.uv.xy * sizeOffset) * size;
			float index3 = round(indices.w);
			float2 texCoord3 = (atlasOffset + float2(fmod(index3, atlasSize), floor(index3 / atlasSize)) + input.uv.xy * sizeOffset) * size;

			float isVisible0 = step(0, index0);
			float isVisible1 = step(0, index1);
			float isVisible2 = step(0, index2);
			float isVisible3 = step(0, index3);

			// Depth
			float depth0 = DecodeFloatRGBA(SAMPLE_TEXTURE2D(_Depth, sampler_Depth, texCoord0)) + (1 - isVisible0);
			float depth1 = DecodeFloatRGBA(SAMPLE_TEXTURE2D(_Depth, sampler_Depth, texCoord1)) + (1 - isVisible1);
			float depth2 = DecodeFloatRGBA(SAMPLE_TEXTURE2D(_Depth, sampler_Depth, texCoord2)) + (1 - isVisible2);
			float depth3 = DecodeFloatRGBA(SAMPLE_TEXTURE2D(_Depth, sampler_Depth, texCoord3)) + (1 - isVisible3);

			float minDepth = min(depth0, min(depth1, min(depth2, depth3)));

			// Get the color of the texture that is closest to the camera at this point
			half4 c0 = SAMPLE_TEXTURE2D(_TextureAtlas, sampler_TextureAtlas, texCoord0) * isVisible0;
			half4 c1 = SAMPLE_TEXTURE2D(_TextureAtlas, sampler_TextureAtlas, texCoord1) * isVisible1;
			half4 c2 = SAMPLE_TEXTURE2D(_TextureAtlas, sampler_TextureAtlas, texCoord2) * isVisible2;
			half4 c3 = SAMPLE_TEXTURE2D(_TextureAtlas, sampler_TextureAtlas, texCoord3) * isVisible3;
			albedo = c0 * step(depth0, minDepth) + c1 * step(depth1, minDepth) + c2 * step(depth2, minDepth) + c3 * step(depth3, minDepth);

			// Specular and smoothness
			half4 ss0 = SAMPLE_TEXTURE2D(_SpecularSmooth, sampler_SpecularSmooth, texCoord0);
			half4 ss1 = SAMPLE_TEXTURE2D(_SpecularSmooth, sampler_SpecularSmooth, texCoord1);
			half4 ss2 = SAMPLE_TEXTURE2D(_SpecularSmooth, sampler_SpecularSmooth, texCoord2);
			half4 ss3 = SAMPLE_TEXTURE2D(_SpecularSmooth, sampler_SpecularSmooth, texCoord3);
			specSmooth = ss0 * step(depth0, minDepth) + ss1 * step(depth1, minDepth) + ss2 * step(depth2, minDepth) + ss3 * step(depth3, minDepth);

			// Normal
			float4 normal0 = SAMPLE_TEXTURE2D(_Normal, sampler_Normal, texCoord0);
			float4 normal1 = SAMPLE_TEXTURE2D(_Normal, sampler_Normal, texCoord1);
			float4 normal2 = SAMPLE_TEXTURE2D(_Normal, sampler_Normal, texCoord2);
			float4 normal3 = SAMPLE_TEXTURE2D(_Normal, sampler_Normal, texCoord3);
			float4 packedNormal = normal0 * step(depth0, minDepth) + normal1 * step(depth1, minDepth) + normal2 * step(depth2, minDepth) + normal3 * step(depth3, minDepth);

			normalTS = UnpackNormal(packedNormal);
		}

		ENDHLSL

		// Forward Lit Pass
		Pass
		{
			Name "ForwardLit"
			Tags { "LightMode" = "UniversalForward" }

			Cull Off

			HLSLPROGRAM
			#pragma vertex VertexPass
			#pragma fragment FragmentPass

			#pragma multi_compile_instancing
			#pragma instancing_options renderinglayer

			#pragma multi_compile _ SMOOTH_TEXTURE
			#pragma multi_compile _ SMOOTH_WIDTH
			#pragma multi_compile _ SMOOTH_HEIGHT
			#pragma multi_compile _ GRASS_RENDERTEXTURE_INTERACTION

			// URP Keywords
			#pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
			#pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
			#pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
			#pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
			#pragma multi_compile _ SHADOWS_SHADOWMASK
			#pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _SCREEN_SPACE_IRRADIANCE
            #pragma multi_compile_fragment _ _DBUFFER_MRT1 _DBUFFER_MRT2 _DBUFFER_MRT3
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
			#pragma multi_compile_fog

			// Unity 2022.2+ / Unity 6 forward+ rendering
			#if defined(UNITY_2022_2_OR_NEWER)
				#pragma multi_compile _ _FORWARD_PLUS
			#endif

			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

			half4 FragmentPass(Varyings input) : SV_Target
			{
				half3 viewDirWS = GetWorldSpaceNormalizeViewDir(input.positionWS);

				// If the billboard is facing away from the camera, flip it
				if (dot(viewDirWS, input.normalWS) < 0)
				{
					input.normalWS = -input.normalWS;
				}

				UNITY_SETUP_INSTANCE_ID(input);
				UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

				half4 albedo;
				half4 specSmooth;
				half3 normalTS;
				CalculateAtlasData(input, albedo, specSmooth, normalTS);

				// Apply burn color
				albedo.rgb *= input.burnColor;

				// Alpha cutoff with smoothing
				#if defined(SMOOTH_TEXTURE)
					albedo.a *= input.smoothing;
				#endif

				clip(albedo.a - _Cutoff);

				// Calculate world space normal from tangent space
				float3 bitangent = cross(input.normalWS, input.tangentWS.xyz) * input.tangentWS.w;
				float3x3 tangentToWorld = float3x3(input.tangentWS.xyz, bitangent, input.normalWS);
				float3 normalWS = normalize(mul(normalTS, tangentToWorld));

				// Setup input data for lighting
				InputData inputData = (InputData)0;
				inputData.positionWS = input.positionWS;
				inputData.normalWS = normalWS;
				inputData.viewDirectionWS = viewDirWS;

				// #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
					// inputData.shadowCoord = input.shadowCoord;
				// #elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
					inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
				// #else
					// inputData.shadowCoord = float4(0, 0, 0, 0);
				// #endif

				Light mainLight = GetMainLight(inputData.shadowCoord);

				inputData.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), 0);
				inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
				inputData.bakedGI = SampleSH(normalWS);

				// Surface data
				SurfaceData surfaceData = (SurfaceData)0;
				surfaceData.albedo = albedo.rgb;
				surfaceData.specular = specSmooth.rgb;
				surfaceData.smoothness = specSmooth.a;
				surfaceData.normalTS = normalTS;
				surfaceData.alpha = 1.0;
				surfaceData.occlusion = 1.0;

				// Calculate main lighting
				half4 color = UniversalFragmentPBR(inputData, surfaceData);

				// Add simplified subsurface scattering (direct light)
				half backNdotL = saturate(dot(-normalWS, mainLight.direction));
				half3 subsurface = albedo.rgb * _Subsurface * backNdotL * mainLight.color * mainLight.shadowAttenuation;
				color.rgb += subsurface;

				// Apply fog
				color.rgb = MixFog(color.rgb, inputData.fogCoord);

				return color;
			}
			ENDHLSL
		}

		// Shadow Caster Pass
		Pass
		{
			Name "ShadowCaster"
			Tags { "LightMode" = "ShadowCaster" }

			ZWrite On
			ZTest LEqual
			ColorMask 0
			Cull Off

			HLSLPROGRAM
			#pragma vertex ShadowPassVertex
			#pragma fragment ShadowPassFragment

			#pragma multi_compile_instancing
			#pragma multi_compile _ SMOOTH_TEXTURE
			#pragma multi_compile _ SMOOTH_WIDTH
			#pragma multi_compile _ SMOOTH_HEIGHT
			#pragma multi_compile _ GRASS_RENDERTEXTURE_INTERACTION

			#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

			float3 _LightDirection;
			float3 _LightPosition;

			struct ShadowVaryings
			{
				float4 positionCS   : SV_POSITION;
				float2 uv           : TEXCOORD0;
				float4 indices      : TEXCOORD1;
				float  smoothing    : TEXCOORD2;
				UNITY_VERTEX_INPUT_INSTANCE_ID
				UNITY_VERTEX_OUTPUT_STEREO
			};

			ShadowVaryings ShadowPassVertex(Attributes input)
			{
				ShadowVaryings output = (ShadowVaryings)0;

				UNITY_SETUP_INSTANCE_ID(input);
				UNITY_TRANSFER_INSTANCE_ID(input, output);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

				// Calculate smoothing for instancing
				float3 originalPos;
				float smoothing;

				#if defined(GRASS_USE_INSTANCING)
					originalPos = UNITY_ACCESS_INSTANCED_PROP(InstancedProps, _InstancePosSmoothing).xyz;
					originalPos.y = input.color.y;
					smoothing = UNITY_ACCESS_INSTANCED_PROP(InstancedProps, _InstancePosSmoothing).w;
					#if defined(SMOOTH_HEIGHT)
						input.positionOS.y *= smoothing;
					#endif
					#if defined(SMOOTH_WIDTH)
						input.positionOS.xz *= smoothing;
					#endif
				#else
					originalPos = input.color.xyz;
					smoothing = input.color.a;
				#endif

				output.smoothing = smoothing;

				// Calculate interaction
				half3 interaction;
				half4 burnFactor;

				#if defined(GRASS_RENDERTEXTURE_INTERACTION)
					float2 coords = (originalPos.xz - _GrassRenderTextureArea.xy) / _GrassRenderTextureArea.zw;
					half4 interactionTexture = SAMPLE_TEXTURE2D_LOD(_GrassRenderTextureInteraction, sampler_GrassRenderTextureInteraction, coords, 0);
					interaction = normalize(interactionTexture.rgb * 2 - float3(1, 1, 1));
					burnFactor = SAMPLE_TEXTURE2D_LOD(_GrassRenderTextureBurn, sampler_GrassRenderTextureBurn, coords, 0);
				#else
					interaction = half3(0, 0, 1);
					burnFactor = half4(1, 1, 1, 1);
				#endif

				// Apply burn
				input.positionOS.y *= burnFactor.a;

				// Calculations for wind and interaction
				half2 windDir = wind(originalPos, _WindRotation);
				half segment = originalPos.y;
				half sqrSegment = segment * segment;

				// Wind wobble
				#if defined(GRASS_USE_INSTANCING)
					float2 offset = float2(0, 0);
				#else
					float2 offset = mul(unity_WorldToObject, float4(originalPos, 1)).xz;
				#endif

				input.positionOS.xz -= offset;

				#if defined(GRASS_RENDERTEXTURE_INTERACTION)
					float interactionHeight = pow(interaction.z, 2);
					input.positionOS.xz *= 1 + segment * length(windDir.xy) * interactionHeight * _WindWobble;
				#else
					input.positionOS.xz *= 1 + segment * length(windDir.xy) * _WindWobble;
				#endif

				input.positionOS.xz += offset;

				float3 pos = TransformObjectToWorld(input.positionOS.xyz);

				// Apply interaction
				#if defined(GRASS_RENDERTEXTURE_INTERACTION)
					pos.xz += (windDir.xy * interactionHeight + interaction.xy) * sqrSegment * _SoftnessFactor;
					pos.y -= length(windDir.xy + interaction.xy) * sqrSegment * 0.5f * _SoftnessFactor;
					pos.y *= max(interactionHeight, 0.01);
				#else
					pos.xz += windDir.xy * sqrSegment * _SoftnessFactor;
					pos.y -= length(windDir) * sqrSegment * 0.5f * _SoftnessFactor;
				#endif

				// Use original grass height, to prevent vertices at the floor from moving
				input.positionOS.xyz = TransformWorldToObject(pos);

				// Discard the triangle if it's burned away
				if (burnFactor.a < 0.1f)
				{
					input.positionOS = float4(0, 0, 0, 0);
				}

				float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
				float3 normalWS = TransformObjectToWorldNormal(input.normalOS);

				#if _CASTING_PUNCTUAL_LIGHT_SHADOW
					float3 lightDirectionWS = normalize(_LightPosition - positionWS);
				#else
					float3 lightDirectionWS = _LightDirection;
				#endif

				output.positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));

				#if UNITY_REVERSED_Z
					output.positionCS.z = min(output.positionCS.z, UNITY_NEAR_CLIP_VALUE);
				#else
					output.positionCS.z = max(output.positionCS.z, UNITY_NEAR_CLIP_VALUE);
				#endif

				output.uv = input.texcoord.xy;

				#if defined(GRASS_USE_INSTANCING)
					output.indices = UNITY_ACCESS_INSTANCED_PROP(InstancedProps, _InstanceAtlasIndices);
				#else
					output.indices = float4(input.texcoord1, input.texcoord2);
				#endif

				return output;
			}

			half4 ShadowPassFragment(ShadowVaryings input) : SV_TARGET
			{
				UNITY_SETUP_INSTANCE_ID(input);

				float atlasSize = max(_AtlasSize, 1);
				float size = 1.0 / atlasSize;
				float2 atlasOffset = float2(_AtlasOffset, _AtlasOffset);
				float sizeOffset = 1 - 2 * _AtlasOffset;

				float4 indices = input.indices;

				float index0 = round(indices.x);
				float2 texCoord0 = (atlasOffset + float2(fmod(index0, atlasSize), floor(index0 / atlasSize)) + input.uv * sizeOffset) * size;
				float index1 = round(indices.y);
				float2 texCoord1 = (atlasOffset + float2(fmod(index1, atlasSize), floor(index1 / atlasSize)) + input.uv * sizeOffset) * size;
				float index2 = round(indices.z);
				float2 texCoord2 = (atlasOffset + float2(fmod(index2, atlasSize), floor(index2 / atlasSize)) + input.uv * sizeOffset) * size;
				float index3 = round(indices.w);
				float2 texCoord3 = (atlasOffset + float2(fmod(index3, atlasSize), floor(index3 / atlasSize)) + input.uv * sizeOffset) * size;

				float isVisible0 = step(0, index0);
				float isVisible1 = step(0, index1);
				float isVisible2 = step(0, index2);
				float isVisible3 = step(0, index3);

				float depth0 = DecodeFloatRGBA(SAMPLE_TEXTURE2D(_Depth, sampler_Depth, texCoord0)) + (1 - isVisible0);
				float depth1 = DecodeFloatRGBA(SAMPLE_TEXTURE2D(_Depth, sampler_Depth, texCoord1)) + (1 - isVisible1);
				float depth2 = DecodeFloatRGBA(SAMPLE_TEXTURE2D(_Depth, sampler_Depth, texCoord2)) + (1 - isVisible2);
				float depth3 = DecodeFloatRGBA(SAMPLE_TEXTURE2D(_Depth, sampler_Depth, texCoord3)) + (1 - isVisible3);

				float minDepth = min(depth0, min(depth1, min(depth2, depth3)));

				half4 c0 = SAMPLE_TEXTURE2D(_TextureAtlas, sampler_TextureAtlas, texCoord0) * isVisible0;
				half4 c1 = SAMPLE_TEXTURE2D(_TextureAtlas, sampler_TextureAtlas, texCoord1) * isVisible1;
				half4 c2 = SAMPLE_TEXTURE2D(_TextureAtlas, sampler_TextureAtlas, texCoord2) * isVisible2;
				half4 c3 = SAMPLE_TEXTURE2D(_TextureAtlas, sampler_TextureAtlas, texCoord3) * isVisible3;
				half4 albedo = c0 * step(depth0, minDepth) + c1 * step(depth1, minDepth) + c2 * step(depth2, minDepth) + c3 * step(depth3, minDepth);

				#if defined(SMOOTH_TEXTURE)
					albedo.a *= input.smoothing;
				#endif

				clip(albedo.a - _Cutoff);

				return 0;
			}
			ENDHLSL
		}

		// Depth Only Pass
		Pass
		{
			Name "DepthOnly"
			Tags { "LightMode" = "DepthOnly" }

			ZWrite On
			ColorMask R
			Cull Off

			HLSLPROGRAM
			#pragma vertex DepthOnlyVertex
			#pragma fragment DepthOnlyFragment

			#pragma multi_compile_instancing
			#pragma multi_compile _ SMOOTH_TEXTURE
			#pragma multi_compile _ SMOOTH_WIDTH
			#pragma multi_compile _ SMOOTH_HEIGHT
			#pragma multi_compile _ GRASS_RENDERTEXTURE_INTERACTION

			struct DepthVaryings
			{
				float4 positionCS   : SV_POSITION;
				float2 uv           : TEXCOORD0;
				float4 indices      : TEXCOORD1;
				float  smoothing    : TEXCOORD2;
				UNITY_VERTEX_INPUT_INSTANCE_ID
				UNITY_VERTEX_OUTPUT_STEREO
			};

			DepthVaryings DepthOnlyVertex(Attributes input)
			{
				DepthVaryings output = (DepthVaryings)0;

				UNITY_SETUP_INSTANCE_ID(input);
				UNITY_TRANSFER_INSTANCE_ID(input, output);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

				// Calculate smoothing for instancing
				float3 originalPos;
				float smoothing;

				#if defined(GRASS_USE_INSTANCING)
					originalPos = UNITY_ACCESS_INSTANCED_PROP(InstancedProps, _InstancePosSmoothing).xyz;
					originalPos.y = input.color.y;
					smoothing = UNITY_ACCESS_INSTANCED_PROP(InstancedProps, _InstancePosSmoothing).w;
					#if defined(SMOOTH_HEIGHT)
						input.positionOS.y *= smoothing;
					#endif
					#if defined(SMOOTH_WIDTH)
						input.positionOS.xz *= smoothing;
					#endif
				#else
					originalPos = input.color.xyz;
					smoothing = input.color.a;
				#endif

				output.smoothing = smoothing;

				// Calculate interaction
				half3 interaction;
				half4 burnFactor;

				#if defined(GRASS_RENDERTEXTURE_INTERACTION)
					float2 coords = (originalPos.xz - _GrassRenderTextureArea.xy) / _GrassRenderTextureArea.zw;
					half4 interactionTexture = SAMPLE_TEXTURE2D_LOD(_GrassRenderTextureInteraction, sampler_GrassRenderTextureInteraction, coords, 0);
					interaction = normalize(interactionTexture.rgb * 2 - float3(1, 1, 1));
					burnFactor = SAMPLE_TEXTURE2D_LOD(_GrassRenderTextureBurn, sampler_GrassRenderTextureBurn, coords, 0);
				#else
					interaction = half3(0, 0, 1);
					burnFactor = half4(1, 1, 1, 1);
				#endif

				// Apply burn
				input.positionOS.y *= burnFactor.a;

				// Calculations for wind and interaction
				half2 windDir = wind(originalPos, _WindRotation);
				half segment = originalPos.y;
				half sqrSegment = segment * segment;

				// Wind wobble
				#if defined(GRASS_USE_INSTANCING)
					float2 offset = float2(0, 0);
				#else
					float2 offset = mul(unity_WorldToObject, float4(originalPos, 1)).xz;
				#endif

				input.positionOS.xz -= offset;

				#if defined(GRASS_RENDERTEXTURE_INTERACTION)
					float interactionHeight = pow(interaction.z, 2);
					input.positionOS.xz *= 1 + segment * length(windDir.xy) * interactionHeight * _WindWobble;
				#else
					input.positionOS.xz *= 1 + segment * length(windDir.xy) * _WindWobble;
				#endif

				input.positionOS.xz += offset;

				float3 pos = TransformObjectToWorld(input.positionOS.xyz);

				// Apply interaction
				#if defined(GRASS_RENDERTEXTURE_INTERACTION)
					pos.xz += (windDir.xy * interactionHeight + interaction.xy) * sqrSegment * _SoftnessFactor;
					pos.y -= length(windDir.xy + interaction.xy) * sqrSegment * 0.5f * _SoftnessFactor;
					pos.y *= max(interactionHeight, 0.01);
				#else
					pos.xz += windDir.xy * sqrSegment * _SoftnessFactor;
					pos.y -= length(windDir) * sqrSegment * 0.5f * _SoftnessFactor;
				#endif

				// Use original grass height, to prevent vertices at the floor from moving
				input.positionOS.xyz = TransformWorldToObject(pos);

				// Discard the triangle if it's burned away
				if (burnFactor.a < 0.1f)
				{
					input.positionOS = float4(0, 0, 0, 0);
				}

				output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
				output.uv = input.texcoord.xy;

				#if defined(GRASS_USE_INSTANCING)
					output.indices = UNITY_ACCESS_INSTANCED_PROP(InstancedProps, _InstanceAtlasIndices);
				#else
					output.indices = float4(input.texcoord1, input.texcoord2);
				#endif

				return output;
			}

			half4 DepthOnlyFragment(DepthVaryings input) : SV_TARGET
			{
				UNITY_SETUP_INSTANCE_ID(input);

				float atlasSize = max(_AtlasSize, 1);
				float size = 1.0 / atlasSize;
				float2 atlasOffset = float2(_AtlasOffset, _AtlasOffset);
				float sizeOffset = 1 - 2 * _AtlasOffset;

				float4 indices = input.indices;

				float index0 = round(indices.x);
				float2 texCoord0 = (atlasOffset + float2(fmod(index0, atlasSize), floor(index0 / atlasSize)) + input.uv * sizeOffset) * size;
				float index1 = round(indices.y);
				float2 texCoord1 = (atlasOffset + float2(fmod(index1, atlasSize), floor(index1 / atlasSize)) + input.uv * sizeOffset) * size;
				float index2 = round(indices.z);
				float2 texCoord2 = (atlasOffset + float2(fmod(index2, atlasSize), floor(index2 / atlasSize)) + input.uv * sizeOffset) * size;
				float index3 = round(indices.w);
				float2 texCoord3 = (atlasOffset + float2(fmod(index3, atlasSize), floor(index3 / atlasSize)) + input.uv * sizeOffset) * size;

				float isVisible0 = step(0, index0);
				float isVisible1 = step(0, index1);
				float isVisible2 = step(0, index2);
				float isVisible3 = step(0, index3);

				float depth0 = DecodeFloatRGBA(SAMPLE_TEXTURE2D(_Depth, sampler_Depth, texCoord0)) + (1 - isVisible0);
				float depth1 = DecodeFloatRGBA(SAMPLE_TEXTURE2D(_Depth, sampler_Depth, texCoord1)) + (1 - isVisible1);
				float depth2 = DecodeFloatRGBA(SAMPLE_TEXTURE2D(_Depth, sampler_Depth, texCoord2)) + (1 - isVisible2);
				float depth3 = DecodeFloatRGBA(SAMPLE_TEXTURE2D(_Depth, sampler_Depth, texCoord3)) + (1 - isVisible3);

				float minDepth = min(depth0, min(depth1, min(depth2, depth3)));

				half4 c0 = SAMPLE_TEXTURE2D(_TextureAtlas, sampler_TextureAtlas, texCoord0) * isVisible0;
				half4 c1 = SAMPLE_TEXTURE2D(_TextureAtlas, sampler_TextureAtlas, texCoord1) * isVisible1;
				half4 c2 = SAMPLE_TEXTURE2D(_TextureAtlas, sampler_TextureAtlas, texCoord2) * isVisible2;
				half4 c3 = SAMPLE_TEXTURE2D(_TextureAtlas, sampler_TextureAtlas, texCoord3) * isVisible3;
				half4 albedo = c0 * step(depth0, minDepth) + c1 * step(depth1, minDepth) + c2 * step(depth2, minDepth) + c3 * step(depth3, minDepth);

				#if defined(SMOOTH_TEXTURE)
					albedo.a *= input.smoothing;
				#endif

				clip(albedo.a - _Cutoff);

				return input.positionCS.z;
			}
			ENDHLSL
		}

		// Depth Normals Pass (Unity 2020.2+)
		Pass
		{
			Name "DepthNormals"
			Tags { "LightMode" = "DepthNormals" }

			ZWrite On
			Cull Off

			HLSLPROGRAM
			#pragma vertex DepthNormalsVertex
			#pragma fragment DepthNormalsFragment

			#pragma multi_compile_instancing
			#pragma multi_compile _ SMOOTH_TEXTURE
			#pragma multi_compile _ SMOOTH_WIDTH
			#pragma multi_compile _ SMOOTH_HEIGHT
			#pragma multi_compile _ GRASS_RENDERTEXTURE_INTERACTION

			struct DepthNormalsVaryings
			{
				float4 positionCS   : SV_POSITION;
				float2 uv           : TEXCOORD0;
				float4 indices      : TEXCOORD1;
				float  smoothing    : TEXCOORD2;
				float3 normalWS     : TEXCOORD3;
				UNITY_VERTEX_INPUT_INSTANCE_ID
				UNITY_VERTEX_OUTPUT_STEREO
			};

			DepthNormalsVaryings DepthNormalsVertex(Attributes input)
			{
				DepthNormalsVaryings output = (DepthNormalsVaryings)0;

				UNITY_SETUP_INSTANCE_ID(input);
				UNITY_TRANSFER_INSTANCE_ID(input, output);
				UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

				// Calculate smoothing for instancing
				float3 originalPos;
				float smoothing;

				#if defined(GRASS_USE_INSTANCING)
					originalPos = UNITY_ACCESS_INSTANCED_PROP(InstancedProps, _InstancePosSmoothing).xyz;
					originalPos.y = input.color.y;
					smoothing = UNITY_ACCESS_INSTANCED_PROP(InstancedProps, _InstancePosSmoothing).w;
					#if defined(SMOOTH_HEIGHT)
						input.positionOS.y *= smoothing;
					#endif
					#if defined(SMOOTH_WIDTH)
						input.positionOS.xz *= smoothing;
					#endif
				#else
					originalPos = input.color.xyz;
					smoothing = input.color.a;
				#endif

				output.smoothing = smoothing;

				// Calculate interaction
				half3 interaction;
				half4 burnFactor;

				#if defined(GRASS_RENDERTEXTURE_INTERACTION)
					float2 coords = (originalPos.xz - _GrassRenderTextureArea.xy) / _GrassRenderTextureArea.zw;
					half4 interactionTexture = SAMPLE_TEXTURE2D_LOD(_GrassRenderTextureInteraction, sampler_GrassRenderTextureInteraction, coords, 0);
					interaction = normalize(interactionTexture.rgb * 2 - float3(1, 1, 1));
					burnFactor = SAMPLE_TEXTURE2D_LOD(_GrassRenderTextureBurn, sampler_GrassRenderTextureBurn, coords, 0);
				#else
					interaction = half3(0, 0, 1);
					burnFactor = half4(1, 1, 1, 1);
				#endif

				// Apply burn
				input.positionOS.y *= burnFactor.a;

				// Calculations for wind and interaction
				half2 windDir = wind(originalPos, _WindRotation);
				half segment = originalPos.y;
				half sqrSegment = segment * segment;

				// Wind wobble
				#if defined(GRASS_USE_INSTANCING)
					float2 offset = float2(0, 0);
				#else
					float2 offset = mul(unity_WorldToObject, float4(originalPos, 1)).xz;
				#endif

				input.positionOS.xz -= offset;

				#if defined(GRASS_RENDERTEXTURE_INTERACTION)
					float interactionHeight = pow(interaction.z, 2);
					input.positionOS.xz *= 1 + segment * length(windDir.xy) * interactionHeight * _WindWobble;
				#else
					input.positionOS.xz *= 1 + segment * length(windDir.xy) * _WindWobble;
				#endif

				input.positionOS.xz += offset;

				float3 pos = TransformObjectToWorld(input.positionOS.xyz);

				// Apply interaction
				#if defined(GRASS_RENDERTEXTURE_INTERACTION)
					pos.xz += (windDir.xy * interactionHeight + interaction.xy) * sqrSegment * _SoftnessFactor;
					pos.y -= length(windDir.xy + interaction.xy) * sqrSegment * 0.5f * _SoftnessFactor;
					pos.y *= max(interactionHeight, 0.01);
				#else
					pos.xz += windDir.xy * sqrSegment * _SoftnessFactor;
					pos.y -= length(windDir) * sqrSegment * 0.5f * _SoftnessFactor;
				#endif

				// Use original grass height, to prevent vertices at the floor from moving
				input.positionOS.xyz = TransformWorldToObject(pos);

				// Discard the triangle if it's burned away
				if (burnFactor.a < 0.1f)
				{
					input.positionOS = float4(0, 0, 0, 0);
				}

				output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
				output.normalWS = TransformObjectToWorldNormal(input.normalOS);
				output.uv = input.texcoord.xy;

				#if defined(GRASS_USE_INSTANCING)
					output.indices = UNITY_ACCESS_INSTANCED_PROP(InstancedProps, _InstanceAtlasIndices);
				#else
					output.indices = float4(input.texcoord1, input.texcoord2);
				#endif

				return output;
			}

			half4 DepthNormalsFragment(DepthNormalsVaryings input) : SV_TARGET
			{
				UNITY_SETUP_INSTANCE_ID(input);

				float atlasSize = max(_AtlasSize, 1);
				float size = 1.0 / atlasSize;
				float2 atlasOffset = float2(_AtlasOffset, _AtlasOffset);
				float sizeOffset = 1 - 2 * _AtlasOffset;

				float4 indices = input.indices;

				float index0 = round(indices.x);
				float2 texCoord0 = (atlasOffset + float2(fmod(index0, atlasSize), floor(index0 / atlasSize)) + input.uv * sizeOffset) * size;
				float index1 = round(indices.y);
				float2 texCoord1 = (atlasOffset + float2(fmod(index1, atlasSize), floor(index1 / atlasSize)) + input.uv * sizeOffset) * size;
				float index2 = round(indices.z);
				float2 texCoord2 = (atlasOffset + float2(fmod(index2, atlasSize), floor(index2 / atlasSize)) + input.uv * sizeOffset) * size;
				float index3 = round(indices.w);
				float2 texCoord3 = (atlasOffset + float2(fmod(index3, atlasSize), floor(index3 / atlasSize)) + input.uv * sizeOffset) * size;

				float isVisible0 = step(0, index0);
				float isVisible1 = step(0, index1);
				float isVisible2 = step(0, index2);
				float isVisible3 = step(0, index3);

				float depth0 = DecodeFloatRGBA(SAMPLE_TEXTURE2D(_Depth, sampler_Depth, texCoord0)) + (1 - isVisible0);
				float depth1 = DecodeFloatRGBA(SAMPLE_TEXTURE2D(_Depth, sampler_Depth, texCoord1)) + (1 - isVisible1);
				float depth2 = DecodeFloatRGBA(SAMPLE_TEXTURE2D(_Depth, sampler_Depth, texCoord2)) + (1 - isVisible2);
				float depth3 = DecodeFloatRGBA(SAMPLE_TEXTURE2D(_Depth, sampler_Depth, texCoord3)) + (1 - isVisible3);

				float minDepth = min(depth0, min(depth1, min(depth2, depth3)));

				half4 c0 = SAMPLE_TEXTURE2D(_TextureAtlas, sampler_TextureAtlas, texCoord0) * isVisible0;
				half4 c1 = SAMPLE_TEXTURE2D(_TextureAtlas, sampler_TextureAtlas, texCoord1) * isVisible1;
				half4 c2 = SAMPLE_TEXTURE2D(_TextureAtlas, sampler_TextureAtlas, texCoord2) * isVisible2;
				half4 c3 = SAMPLE_TEXTURE2D(_TextureAtlas, sampler_TextureAtlas, texCoord3) * isVisible3;
				half4 albedo = c0 * step(depth0, minDepth) + c1 * step(depth1, minDepth) + c2 * step(depth2, minDepth) + c3 * step(depth3, minDepth);

				#if defined(SMOOTH_TEXTURE)
					albedo.a *= input.smoothing;
				#endif

				clip(albedo.a - _Cutoff);

				return half4(NormalizeNormalPerPixel(input.normalWS), 0.0);
			}
			ENDHLSL
		}
	}

	// Fallback for older Unity versions or non-URP
	Fallback "Stix Games/GrassFallback"
}
