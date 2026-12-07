
using UnityEngine;

[RequireComponent(typeof(Camera))]
public class RayTracing : MonoBehaviour
{
    [Header("Ray Tracing Settings")]
    public ComputeShader rayTracingShader;
    public Material skyboxMaterial;

    [Header("Lighting Settings")]
    public Light directionalLight;
    public Vector3 albedo = Vector3.one;

    [Header("Reflection Settings")]
    [Range(0.0f, 1.0f)]
    public float specular = 0.8f;

    [Range(1, 10)]
    public int maxReflections = 3;

    private Camera currentCamera;
    private RenderTexture target;

    private int kernelIndex;

    private void OnEnable()
    {
        currentCamera = GetComponent<Camera>();

        if (rayTracingShader == null)
        {
            Debug.LogError("Compute Shader is not assigned!");
            enabled = false;
            return;
        }

        kernelIndex = rayTracingShader.FindKernel("CSMain");
    }

    private void OnRenderImage(
        RenderTexture source,
        RenderTexture destination)
    {
        if (rayTracingShader == null ||
            directionalLight == null ||
            skyboxMaterial == null)
        {
            Graphics.Blit(source, destination);
            return;
        }

        // Get the skybox texture.
        Texture skyboxTexture =
            skyboxMaterial.GetTexture("_MainTex");

        if (skyboxTexture == null)
        {
            Debug.LogError("Skybox texture is not assigned!");
            Graphics.Blit(source, destination);
            return;
        }

        // Initialize the output texture.
        InitRenderTexture(source.width, source.height);

        rayTracingShader.SetInt("_Width", target.width);
        rayTracingShader.SetInt("_Height", target.height);

        // Pass camera matrices.
        Matrix4x4 projectionMatrix =
            GL.GetGPUProjectionMatrix(
                currentCamera.projectionMatrix, true);

        rayTracingShader.SetMatrix(
            "_CameraInverseProjection",
            projectionMatrix.inverse
        );

        rayTracingShader.SetMatrix(
            "_CameraToWorld",
            currentCamera.cameraToWorldMatrix
        );

        // Pass lighting parameters.
        rayTracingShader.SetVector(
            "_LightDirection",
            directionalLight.transform.forward.normalized
        );

        rayTracingShader.SetFloat(
            "_LightIntensity",
            directionalLight.intensity
        );

        rayTracingShader.SetVector("_Albedo", albedo);

        // Pass reflection parameters.
        rayTracingShader.SetFloat("_Specular", specular);
        rayTracingShader.SetInt(
            "_MaxReflections", maxReflections);

        // Bind textures required by the shader.
        rayTracingShader.SetTexture(
            kernelIndex,
            "_SkyboxTexture",
            skyboxTexture
        );

        rayTracingShader.SetTexture(
            kernelIndex, "Result", target);

        rayTracingShader.SetTexture(
            kernelIndex, "Source", source);

        // Execute the compute shader.
        int threadGroupsX =
            Mathf.CeilToInt(target.width / 8.0f);

        int threadGroupsY =
            Mathf.CeilToInt(target.height / 8.0f);

        rayTracingShader.Dispatch(
            kernelIndex,
            threadGroupsX,
            threadGroupsY,
            1
        );

        Graphics.Blit(target, destination);
    }

    private void InitRenderTexture(int width, int height)
    {
        if (target != null &&
            target.width == width &&
            target.height == height)
        {
            return;
        }

        if (target != null)
        {
            target.Release();
            Destroy(target);
        }

        target = new RenderTexture(
            width,
            height,
            0,
            RenderTextureFormat.ARGBFloat
        );

        target.enableRandomWrite = true;
        target.Create();
    }

    private void OnDisable()
    {
        if (target != null)
        {
            target.Release();
            Destroy(target);
            target = null;
        }
    }
}
