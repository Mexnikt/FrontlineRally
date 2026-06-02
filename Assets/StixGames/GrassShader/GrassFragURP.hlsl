#ifndef GRASS_FRAG_URP
#define GRASS_FRAG_URP

// ========================== Universal render pipeline ========================
void InitializeInputData(FS_INPUT input, half3 normal, half3 viewDirWS, out InputData inputData)
{
    inputData = (InputData)0;

    #ifdef _ADDITIONAL_LIGHTS
    inputData.positionWS = input.worldPos;
    #endif

	#if USE_CLUSTER_LIGHT_LOOP || USE_FORWARD_PLUS
	inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.pos);
	#endif

    #if !defined(GRASS_PASS_SHADOWCASTER)
    // No normal map
    inputData.normalWS = normal;

    inputData.normalWS = NormalizeNormalPerPixel(inputData.normalWS);
    viewDirWS = SafeNormalize(viewDirWS);

    inputData.viewDirectionWS = viewDirWS;

    #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
	inputData.shadowCoord = TransformWorldToShadowCoord(input.worldPos);
    #else
    inputData.shadowCoord = float4(0, 0, 0, 0);
    #endif
    inputData.fogCoord = input.fogCoord.x;
    inputData.bakedGI = max(half3(0, 0, 0), SampleSH(inputData.normalWS));
    #endif
}

#if defined(GRASS_PASS_UNIVERSALFORWARD)
half4 frag(FS_INPUT i) : SV_Target
{
	float3 worldPos = i.worldPos;

	SurfaceOutputStandardSpecular o = (SurfaceOutputStandardSpecular)0;
	GrassSurfaceOutput go = (GrassSurfaceOutput)0;

#if defined(GRASS_HYBRID_NORMAL_LIGHTING)
		half3 specularNormal = NormalizeNormalPerPixel(i.specularNormal);
		half3 normal = i.normal;
#else
		half3 normal = i.normal;
#endif

	o.Albedo = 0.0;
	o.Normal = normal;
	o.Emission = 0.0;
	o.Specular = 0;
	o.Smoothness = 1.0;
	o.Occlusion = 1.0;
	o.Alpha = 0.0;
	go.Subsurface = 0.0;

	surf(i, o, go);

	half4 c = 0;

#ifdef _DBUFFER
	float metalness = 0;
    ApplyDecal(i.pos, o.Albedo, o.Specular, o.Normal, metalness, o.Occlusion, o.Smoothness);
#endif

#if defined(GRASS_UNLIT_LIGHTING)
		c = half4(o.Albedo, 1);
#else //Not unlit
		half3 viewDirWS = GetCameraPositionWS() - worldPos;

		InputData inputData;
        InitializeInputData(i, normal, viewDirWS, inputData);

#if defined(GRASS_HYBRID_NORMAL_LIGHTING)
		    c = GrassLighting(inputData, specularNormal, o.Albedo, o.Specular.rgb, o.Smoothness, o.Occlusion, go.Subsurface, o.Emission, o.Alpha);
#else
		    c = GrassLighting(inputData, inputData.normalWS, o.Albedo, o.Specular.rgb, o.Smoothness, o.Occlusion, go.Subsurface, o.Emission, o.Alpha);
#endif

        c.rgb = MixFog(c.rgb, inputData.fogCoord);
#endif //End not unlit block

	c.a = o.Alpha;
	return c;
}
#endif // GRASS_PASS_UNIVERSALFORWARD

#if defined(GRASS_PASS_GBUFFER)
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/UnityGBuffer.hlsl"

FragmentOutput frag(FS_INPUT i) : SV_Target
{
	float3 worldPos = i.worldPos;

	SurfaceOutputStandardSpecular o = (SurfaceOutputStandardSpecular)0;
	GrassSurfaceOutput go = (GrassSurfaceOutput)0;

	#if defined(GRASS_HYBRID_NORMAL_LIGHTING)
	half3 specularNormal = NormalizeNormalPerPixel(i.specularNormal);
	half3 normal = i.normal;
	#else
	half3 normal = i.normal;
	#endif

	o.Albedo = 0.0;
	o.Normal = normal;
	o.Emission = 0.0;
	o.Specular = 0;
	o.Smoothness = 1.0;
	o.Occlusion = 1.0;
	o.Alpha = 0.0;
	go.Subsurface = 0.0;

	surf(i, o, go);

	half4 c = 0;

	#ifdef _DBUFFER
	float metalness = 0;
	ApplyDecal(i.pos, o.Albedo, o.Specular, o.Normal, metalness, o.Occlusion, o.Smoothness);
	#endif

	half3 viewDirWS = GetCameraPositionWS() - worldPos;

	InputData inputData;
	InitializeInputData(i, normal, viewDirWS, inputData);

    BRDFData brdfData;
    InitializeBRDFData(o.Albedo, 0, o.Specular, o.Smoothness, o.Alpha, brdfData);

	Light mainLight = GetMainLight(inputData.shadowCoord, inputData.positionWS, inputData.shadowMask);
	MixRealtimeAndBakedGI(mainLight, inputData.normalWS, inputData.bakedGI, inputData.shadowMask);

	// The grazing leads to really intense lighting effects for grass
	// float realGrazingTerm = brdfData.grazingTerm;
	// brdfData.grazingTerm = 0;
	half3 color = GlobalIllumination(brdfData, inputData.bakedGI, o.Occlusion, inputData.positionWS, inputData.normalWS, inputData.viewDirectionWS);
	// brdfData.grazingTerm = realGrazingTerm;

    return BRDFDataToGbuffer(brdfData, inputData, o.Smoothness, o.Emission + color, o.Occlusion);
}
#endif

#if defined(GRASS_PASS_SHADOWCASTER) || defined(GRASS_PASS_DEPTHONLY) || defined(GRASS_PASS_MOTION_VECTORS)
half4 frag(FS_INPUT i) : SV_Target
{
    float3 worldPos = i.worldPos;

    SurfaceOutputStandardSpecular o = (SurfaceOutputStandardSpecular)0;
    GrassSurfaceOutput go = (GrassSurfaceOutput)0;

    o.Albedo = 0.0;
    o.Normal = float3(0, 0, 0);
    o.Emission = 0.0;
    o.Specular = 0;
    o.Smoothness = 1.0;
    o.Occlusion = 1.0;
    o.Alpha = 0.0;
    go.Subsurface = 0.0;

    // call surface function
    surf(i, o, go);

    return 0;
}
#endif // GRASS_PASS_SHADOWCASTER

#if defined(GRASS_PASS_NORMALDEPTH)
half4 frag(FS_INPUT i) : SV_Target0
{
    float3 worldPos = i.worldPos;

    SurfaceOutputStandardSpecular o = (SurfaceOutputStandardSpecular)0;
    GrassSurfaceOutput go = (GrassSurfaceOutput)0;

    o.Albedo = 0.0;
    o.Normal = float3(0, 0, 0);
    o.Emission = 0.0;
    o.Specular = 0;
    o.Smoothness = 1.0;
    o.Occlusion = 1.0;
    o.Alpha = 0.0;
    go.Subsurface = 0.0;

    // call surface function
    surf(i, o, go);

    return half4(i.normal, 0.0);
}
#endif // GRASS_PASS_SHADOWCASTER

#endif
