
using System.Collections.Generic;
using System.Runtime.InteropServices;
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

    // Data of one triangle passed to the GPU.
    [StructLayout(LayoutKind.Sequential)]
    private struct TriangleData
    {
        public Vector3 vertexA;
        public Vector3 vertexB;
        public Vector3 vertexC;
        public Vector3 color;
    }

    private ComputeBuffer triangleBuffer;
    private int triangleCount;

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

        Texture skyboxTexture =
            skyboxMaterial.GetTexture("_MainTex");

        if (skyboxTexture == null)
        {
            Debug.LogError("Skybox texture is not assigned!");
            Graphics.Blit(source, destination);
            return;
        }

        InitRenderTexture(source.width, source.height);

        // Collect polygonal geometry from the scene.
        UpdateTriangleBuffer();

        rayTracingShader.SetInt("_Width", target.width);
        rayTracingShader.SetInt("_Height", target.height);

        Matrix4x4 projectionMatrix =
            GL.GetGPUProjectionMatrix(
                currentCamera.projectionMatrix, true);

        rayTracingShader.SetMatrix(
            "_CameraInverseProjection",
            projectionMatrix.inverse);

        rayTracingShader.SetMatrix(
            "_CameraToWorld",
            currentCamera.cameraToWorldMatrix);

        // Lighting parameters.
        rayTracingShader.SetVector(
            "_LightDirection",
            directionalLight.transform.forward.normalized);

        rayTracingShader.SetFloat(
            "_LightIntensity",
            directionalLight.intensity);

        rayTracingShader.SetVector("_Albedo", albedo);

        // Reflection parameters.
        rayTracingShader.SetFloat("_Specular", specular);
        rayTracingShader.SetInt(
            "_MaxReflections", maxReflections);

        // Bind polygonal geometry.
        rayTracingShader.SetBuffer(
            kernelIndex, "_Triangles", triangleBuffer);

        rayTracingShader.SetInt(
            "_TriangleCount", triangleCount);

        // Bind textures.
        rayTracingShader.SetTexture(
            kernelIndex, "_SkyboxTexture", skyboxTexture);

        rayTracingShader.SetTexture(
            kernelIndex, "Result", target);

        rayTracingShader.SetTexture(
            kernelIndex, "Source", source);

        int threadGroupsX =
            Mathf.CeilToInt(target.width / 8.0f);

        int threadGroupsY =
            Mathf.CeilToInt(target.height / 8.0f);

        rayTracingShader.Dispatch(
            kernelIndex,
            threadGroupsX,
            threadGroupsY,
            1);

        Graphics.Blit(target, destination);
    }

    // Collect triangles from all active MeshFilters.
    private void UpdateTriangleBuffer()
    {
        MeshFilter[] meshFilters =
            FindObjectsByType<MeshFilter>(
                FindObjectsInactive.Exclude);

        List<TriangleData> triangles =
            new List<TriangleData>();

        foreach (MeshFilter meshFilter in meshFilters)
        {
            Mesh mesh = meshFilter.sharedMesh;

            if (mesh == null || !mesh.isReadable)
                continue;

            MeshRenderer meshRenderer =
                meshFilter.GetComponent<MeshRenderer>();

            if (meshRenderer != null && !meshRenderer.enabled)
                continue;

            Vector3[] vertices = mesh.vertices;
            int[] indices = mesh.triangles;

            Color materialColor = Color.white;

            if (meshRenderer != null &&
                meshRenderer.sharedMaterial != null &&
                meshRenderer.sharedMaterial.HasProperty("_Color"))
            {
                materialColor =
                    meshRenderer.sharedMaterial.color;
            }

            Vector3 triangleColor = new Vector3(
                materialColor.r,
                materialColor.g,
                materialColor.b);

            for (int i = 0; i < indices.Length; i += 3)
            {
                TriangleData triangle = new TriangleData();

                triangle.vertexA =
                    meshFilter.transform.TransformPoint(
                        vertices[indices[i]]);

                triangle.vertexB =
                    meshFilter.transform.TransformPoint(
                        vertices[indices[i + 1]]);

                triangle.vertexC =
                    meshFilter.transform.TransformPoint(
                        vertices[indices[i + 2]]);

                triangle.color = triangleColor;

                triangles.Add(triangle);
            }
        }

        triangleCount = triangles.Count;

        // A buffer must contain at least one element.
        if (triangleCount == 0)
        {
            triangles.Add(new TriangleData());
        }

        // Each triangle contains four Vector3 values.
        const int stride = 48;

        if (triangleBuffer == null ||
            triangleBuffer.count != triangles.Count)
        {
            ReleaseTriangleBuffer();

            triangleBuffer = new ComputeBuffer(
                triangles.Count, stride);
        }

        triangleBuffer.SetData(triangles);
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
            RenderTextureFormat.ARGBFloat);

        target.enableRandomWrite = true;
        target.Create();
    }

    private void ReleaseTriangleBuffer()
    {
        if (triangleBuffer != null)
        {
            triangleBuffer.Release();
            triangleBuffer = null;
        }
    }

    private void OnDisable()
    {
        if (target != null)
        {
            target.Release();
            Destroy(target);
            target = null;
        }

        ReleaseTriangleBuffer();
    }
}
