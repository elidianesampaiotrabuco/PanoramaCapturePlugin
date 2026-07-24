using BepInEx;
using BepInEx.Configuration;
using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace PanoramaCapturePlugin
{
    [BepInPlugin("ekrem.anygame.panoramacapture", "Panorama Capture", "1.1")]
    public class PanoramaCaptureThing : BaseUnityPlugin
    {
        private ConfigEntry<KeyCode> captureKey;

        private Camera captureCamera;
        private int resolution;

        private ConfigEntry<int> panoResolution;

        private void Awake()
        {
            captureKey = Config.Bind("General", "CaptureKey", KeyCode.F2, "Key to capture 360 panorama");

            panoResolution = Config.Bind("General", "Resolution", 1024, "Cubemap face resolution");
            resolution = panoResolution.Value;

            Logger.LogInfo("Panorama Capture Plugin loaded.");
        }

        private void Update()
        {
            if (Input.GetKeyDown(captureKey.Value))
            {
                StartCoroutine(CapturePanorama());
            }
        }

        private System.Collections.IEnumerator CapturePanorama()
        {
            yield return new WaitForEndOfFrame();

            Camera mainCam = Camera.main;

            if (mainCam == null)
            {
                mainCam = FindObjectsOfType<Camera>()
                    .FirstOrDefault(c => c.isActiveAndEnabled && c.targetTexture == null);
            }

            GameObject camObj = new GameObject("PanoramaCamera");
            captureCamera = camObj.AddComponent<Camera>();
            captureCamera.transform.position = mainCam.transform.position;
            captureCamera.transform.rotation = mainCam.transform.rotation;

            captureCamera.CopyFrom(mainCam);
            captureCamera.enabled = false;

            Cubemap cubemap = new Cubemap(resolution, TextureFormat.RGB24, false);
            captureCamera.RenderToCubemap(cubemap);

            Texture2D pano = ConvertCubemapToEquirect(cubemap);

            string path = GetSavePath();
            byte[] png = pano.EncodeToPNG();
            File.WriteAllBytes(path, png);

            Logger.LogInfo($"Panorama saved successfully! Path: {path}");

            Destroy(camObj);
            Destroy(cubemap);
            Destroy(pano);
        }

        private Texture2D ConvertCubemapToEquirect(Cubemap cube)
        {
            int width = resolution * 2;
            int height = resolution;

            Texture2D tex = new Texture2D(width, height, TextureFormat.RGB24, false);

            for (int y = 0; y < height; y++)
            {
                float v = (float)y / height;
                float theta = v * Mathf.PI;

                for (int x = 0; x < width; x++)
                {
                    float u = (float)x / width;
                    float phi = u * Mathf.PI * 2;

                    Vector3 dir = new Vector3(
                        Mathf.Sin(theta) * Mathf.Cos(phi),
                        Mathf.Cos(theta),
                        Mathf.Sin(theta) * Mathf.Sin(phi)
                    );

                    Color col = SampleCubemap(cube, dir);
                    tex.SetPixel(x, y, col);
                }
            }

            tex.Apply();
            return tex;
        }

        private Color SampleCubemap(Cubemap cube, Vector3 dir)
        {
            dir.Normalize();

            float absX = Mathf.Abs(dir.x);
            float absY = Mathf.Abs(dir.y);
            float absZ = Mathf.Abs(dir.z);

            CubemapFace face;
            float u, v;

            if (absX >= absY && absX >= absZ)
            {
                if (dir.x > 0)
                {
                    face = CubemapFace.PositiveX;
                    u = -dir.z / absX;
                    v = dir.y / absX;
                }
                else
                {
                    face = CubemapFace.NegativeX;
                    u = dir.z / absX;
                    v = dir.y / absX;
                }
            }
            else if (absY >= absX && absY >= absZ)
            {
                if (dir.y > 0)
                {
                    face = CubemapFace.PositiveY;
                    u = dir.x / absY;
                    v = -dir.z / absY;
                }
                else
                {
                    face = CubemapFace.NegativeY;
                    u = dir.x / absY;
                    v = dir.z / absY;
                }
            }
            else
            {
                if (dir.z > 0)
                {
                    face = CubemapFace.PositiveZ;
                    u = dir.x / absZ;
                    v = dir.y / absZ;
                }
                else
                {
                    face = CubemapFace.NegativeZ;
                    u = -dir.x / absZ;
                    v = dir.y / absZ;
                }
            }

            u = (u + 1f) * 0.5f;
            v = (v + 1f) * 0.5f;

            return cube.GetPixel(face, (int)(u * resolution), (int)(v * resolution));
        }

        private string GetSavePath()
        {
            string dataPath = Application.dataPath;
            string streamingAssets = Path.Combine(dataPath, "StreamingAssets");
            string panoFolder = Path.Combine(streamingAssets, "Panoramas");

            if (!Directory.Exists(panoFolder))
            {
                Directory.CreateDirectory(panoFolder);
            }

            string filename = $"pano_{DateTime.Now:yyyyMMdd_HHmmss}.png";
            return Path.Combine(panoFolder, filename);
        }
    }
}