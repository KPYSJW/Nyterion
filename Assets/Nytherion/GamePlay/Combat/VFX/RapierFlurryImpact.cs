using System.Collections.Generic;
using Nytherion.Data.ScriptableObjects.Skill;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace Nytherion.GamePlay.Combat
{
    internal sealed class RapierFlurryImpact
    {
        private sealed class Silhouette
        {
            public readonly List<int> pixels = new List<int>();
            public int width;
            public Vector2 origin;
            public float ppu;
            public bool pending;
        }

        private sealed class Burst
        {
            public SpriteRenderer visual;
            public Matrix4x4 pose;
            public Silhouette shape;
            public Sprite[] frames;
            public float started, fps, width;
        }

        private readonly Dictionary<Sprite, Silhouette> shapes = new Dictionary<Sprite, Silhouette>();
        private readonly List<Burst> active = new List<Burst>();
        private readonly Stack<Burst> idle = new Stack<Burst>();
        private readonly System.Random random = new System.Random();

        public void Play(SpriteRenderer body, RapierFlurrySkillData skill, bool enhanced)
        {
            Sprite[] frames = enhanced ? skill.impactFrames : skill.basicImpactFrames;
            if (body == null || !body.enabled || !body.gameObject.activeInHierarchy ||
                body.sprite == null || body.color.a <= 0f ||
                frames == null || frames.Length == 0 || frames[0] == null) return;

            if (!shapes.TryGetValue(body.sprite, out Silhouette shape))
            {
                try
                {
                    shape = ReadShape(body.sprite);
                }
                catch (UnityException exception)
                {
                    // 타격 연출을 읽지 못해도 피해 판정은 계속합니다.
                    Debug.LogWarning($"연속 찌르기 피격 위치를 읽지 못했습니다. {exception.Message}", body);
                    shape = new Silhouette();
                }
                shapes.Add(body.sprite, shape);
            }
            if (!shape.pending && shape.pixels.Count == 0) return;

            Burst burst = idle.Count > 0 ? idle.Pop() : new Burst();
            if (burst.visual == null)
                burst.visual = new GameObject("RapierFlurryImpact").AddComponent<SpriteRenderer>();
            burst.visual.sortingLayerID = body.sortingLayerID;
            burst.visual.sortingOrder = body.sortingOrder + 2;
            burst.pose = body.transform.localToWorldMatrix * Matrix4x4.Scale(
                new Vector3(body.flipX ? -1f : 1f, body.flipY ? -1f : 1f, 1f));
            burst.shape = shape;
            burst.frames = frames;
            burst.width = enhanced ? skill.impactWidth : skill.basicImpactWidth;
            burst.fps = Mathf.Max(1f, enhanced ? skill.impactFramesPerSecond : skill.basicImpactFramesPerSecond);
            active.Add(burst);
            if (!shape.pending) Begin(burst);
        }

        private void Begin(Burst burst)
        {
            Silhouette shape = burst.shape;
            int pixel = shape.pixels[random.Next(shape.pixels.Count)];
            Vector2 point = (shape.origin + new Vector2(pixel % shape.width, pixel / shape.width)) / shape.ppu;
            Transform visual = burst.visual.transform;
            visual.SetPositionAndRotation(burst.pose.MultiplyPoint3x4(point),
                Quaternion.Euler(0f, 0f, (float)random.NextDouble() * 360f));
            Sprite first = burst.frames[0];
            visual.localScale = Vector3.one * (burst.width * first.pixelsPerUnit / first.rect.width);
            burst.visual.sprite = first;
            burst.visual.enabled = true;
            burst.started = Time.time;
            burst.shape = null;
        }

        public void Tick()
        {
            for (int i = active.Count - 1; i >= 0; i--)
            {
                Burst burst = active[i];
                if (burst.shape != null)
                {
                    if (burst.shape.pending) continue;
                    if (burst.shape.pixels.Count == 0) { Release(i); continue; }
                    Begin(burst);
                }
                int frame = Mathf.FloorToInt((Time.time - burst.started) * burst.fps);
                if (frame >= burst.frames.Length) Release(i);
                else burst.visual.sprite = burst.frames[frame];
            }
        }

        private void Release(int index)
        {
            Burst burst = active[index];
            active[index] = active[active.Count - 1];
            active.RemoveAt(active.Count - 1);
            if (burst.visual != null) burst.visual.enabled = false;
            burst.shape = null;
            idle.Push(burst);
        }

        public void StopAll()
        {
            while (active.Count > 0) Release(active.Count - 1);
        }

        public void Dispose()
        {
            StopAll();
            foreach (Burst burst in idle)
                if (burst.visual != null) Object.Destroy(burst.visual.gameObject);
            idle.Clear();
            shapes.Clear();
        }

        // 읽기 전용·압축 텍스처에서도 해당 프레임만 한 번 읽어 불투명 픽셀을 재사용합니다.
        private static Silhouette ReadShape(Sprite sprite)
        {
            Texture2D texture = sprite.texture;
            Rect rect = sprite.textureRect;
            int width = Mathf.RoundToInt(rect.width);
            int height = Mathf.RoundToInt(rect.height);
            var shape = new Silhouette
            {
                width = width,
                ppu = sprite.pixelsPerUnit,
                origin = sprite.textureRectOffset - sprite.pivot + Vector2.one * 0.5f
            };
            if (width <= 0 || height <= 0) return shape;
            RenderTexture previous = RenderTexture.active;
            RenderTexture target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32);
            try
            {
                Graphics.Blit(texture, target, new Vector2(rect.width / texture.width, rect.height / texture.height),
                    new Vector2(rect.x / texture.width, rect.y / texture.height));
                if (SystemInfo.supportsAsyncGPUReadback)
                {
                    AsyncGPUReadback.Request(target, 0, TextureFormat.RGBA32, request =>
                    {
                        try
                        {
                            if (request.hasError) ReadImmediate(target, shape);
                            else Collect(request.GetData<Color32>(), shape);
                        }
                        finally
                        {
                            shape.pending = false;
                            RenderTexture.ReleaseTemporary(target);
                        }
                    });
                    shape.pending = true;
                }
                else ReadImmediate(target, shape);
            }
            finally
            {
                RenderTexture.active = previous;
                if (!shape.pending) RenderTexture.ReleaseTemporary(target);
            }
            return shape;
        }

        private static void ReadImmediate(RenderTexture target, Silhouette shape)
        {
            RenderTexture previous = RenderTexture.active;
            var copy = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
            try
            {
                RenderTexture.active = target;
                copy.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0, false);
                Collect(copy.GetRawTextureData<Color32>(), shape);
            }
            finally
            {
                RenderTexture.active = previous;
                Object.Destroy(copy);
            }
        }

        private static void Collect(NativeArray<Color32> pixels, Silhouette shape)
        {
            for (int i = 0; i < pixels.Length; i++)
                if (pixels[i].a >= 128) shape.pixels.Add(i);
        }
    }
}
