
using UnityEngine;

[RequireComponent(typeof(Camera))]
public class RayTracing : MonoBehaviour
{
    [Header("Ray Tracing Settings")]
    public ComputeShader rayTracingShader;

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

    private void OnRenderImage(RenderTexture source, RenderTexture destination)
    {
        if (rayTracingShader == null)
        {
            Graphics.Blit(source, destination);
            return;
        }

        InitRenderTexture(source.width, source.height);

        rayTracingShader.SetInt("_Width", target.width);
        rayTracingShader.SetInt("_Height", target.height);

        Matrix4x4 projectionMatrix =
            GL.GetGPUProjectionMatrix(currentCamera.projectionMatrix, true);

        rayTracingShader.SetMatrix(
            "_CameraInverseProjection",
            projectionMatrix.inverse
        );

        rayTracingShader.SetMatrix(
            "_CameraToWorld",
            currentCamera.cameraToWorldMatrix
        );

        rayTracingShader.SetTexture(kernelIndex, "Result", target);
        rayTracingShader.SetTexture(kernelIndex, "Source", source);

        int threadGroupsX = Mathf.CeilToInt(target.width / 8.0f);
        int threadGroupsY = Mathf.CeilToInt(target.height / 8.0f);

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
