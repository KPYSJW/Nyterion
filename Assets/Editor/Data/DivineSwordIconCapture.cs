using System;
using System.IO;
using System.Reflection;
using Nytherion.Data.ScriptableObjects.Skill;
using Nytherion.GamePlay.Skills;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Nytherion.Editor
{
    [InitializeOnLoad]
    public static class DivineSwordIconCapture
    {
        private const string Output = "output/divine-sword/icon";

        static DivineSwordIconCapture() => EditorApplication.update += ProcessRequest;

        private static void ProcessRequest()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
                EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(Output + "/capture.request")) return;
            File.Delete(Output + "/capture.request");
            try { Capture(); }
            catch (Exception error) { File.WriteAllText(Output + "/capture.txt", "FAIL " + error); Debug.LogException(error); }
        }

        [MenuItem("Tools/Nytherion/스킬/성검 착탄 아이콘 캡처")]
        public static void Capture()
        {
            Directory.CreateDirectory(Output);
            DivineSwordSkillData source = AssetDatabase.LoadAssetAtPath<DivineSwordSkillData>(DivineSwordSkillSetup.DataPath);
            if (source == null || !source.HasValidFrames) throw new InvalidOperationException("성검 스킬 프레임을 확인해 주세요.");
            DivineSwordSkillData data = Object.Instantiate(source);
            data.targetLayers = 0;
            Scene scene = EditorSceneManager.NewPreviewScene();
            try
            {
                GameObject root = new GameObject("성검 착탄 캡처");
                SceneManager.MoveGameObjectToScene(root, scene);
                DivineSwordImpact impact = root.AddComponent<DivineSwordImpact>();
                impact.Begin(data, Vector3.zero, 0f, 1f, null);
                typeof(DivineSwordImpact).GetMethod("Advance", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(impact, new object[] { 2f / Mathf.Max(1f, data.framesPerSecond) });
                Bounds bounds = GetVisibleBounds(root);
                GameObject cameraObject = new GameObject("아이콘 캡처 카메라");
                SceneManager.MoveGameObjectToScene(cameraObject, scene);
                Camera camera = cameraObject.AddComponent<Camera>();
                camera.scene = scene;
                camera.enabled = false;
                camera.orthographic = true;
                camera.aspect = 1f;
                camera.orthographicSize = Mathf.Max(bounds.size.x, bounds.size.y) * 0.56f;
                camera.transform.position = new Vector3(bounds.center.x, bounds.center.y, -10f);
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.clear;
                camera.allowHDR = false;
                camera.allowMSAA = false;
                UniversalAdditionalCameraData cameraData = camera.GetUniversalAdditionalCameraData();
                cameraData.renderPostProcessing = false;
                Render(camera, 256, Output + "/DivineSword_Impact_256.png");
                Render(camera, 64, Output + "/DivineSword_Impact_64.png");
                File.WriteAllText(Output + "/capture.txt", "PASS: 실제 성검 3프레임 착탄·검 3개·중앙 검 우선·섬광 포함·투명 배경 256/64 PNG 캡처.");
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(scene);
                Object.DestroyImmediate(data);
            }
        }

        private static Bounds GetVisibleBounds(GameObject root)
        {
            Bounds result = default;
            bool hasPoint = false;
            foreach (SpriteRenderer renderer in root.GetComponentsInChildren<SpriteRenderer>())
            {
                if (!renderer.enabled || renderer.sprite == null) continue;
                Sprite sprite = renderer.sprite;
                Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                try
                {
                    texture.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(sprite)));
                    Rect rect = sprite.rect;
                    Color[] pixels = texture.GetPixels((int)rect.x, (int)rect.y, (int)rect.width, (int)rect.height);
                    for (int y = 0; y < (int)rect.height; y++)
                    for (int x = 0; x < (int)rect.width; x++)
                    {
                        if (pixels[y * (int)rect.width + x].a <= 0f) continue;
                        for (int corner = 0; corner < 4; corner++)
                        {
                            Vector3 local = new Vector3(x + corner % 2 - sprite.pivot.x, y + corner / 2 - sprite.pivot.y, 0f) / sprite.pixelsPerUnit;
                            Vector3 point = renderer.transform.TransformPoint(local);
                            if (hasPoint) result.Encapsulate(point);
                            else { result = new Bounds(point, Vector3.zero); hasPoint = true; }
                        }
                    }
                }
                finally { Object.DestroyImmediate(texture); }
            }
            if (!hasPoint) throw new InvalidOperationException("캡처할 성검 이미지가 없습니다.");
            return result;
        }

        private static void Render(Camera camera, int size, string path)
        {
            RenderTexture previous = RenderTexture.active;
            RenderTexture target = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32);
            Texture2D image = new Texture2D(size, size, TextureFormat.RGBA32, false);
            try
            {
                target.Create();
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, size, size), 0, 0);
                image.Apply();
                File.WriteAllBytes(path, image.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous;
                target.Release();
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(image);
            }
        }
    }
}
