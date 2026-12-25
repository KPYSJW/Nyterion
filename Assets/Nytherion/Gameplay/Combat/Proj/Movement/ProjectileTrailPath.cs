using UnityEngine;

namespace Nytherion.GamePlay.Combat
{
    // 이동한 거리로 경로를 조회해 속도가 변해도 꼬리 길이를 유지합니다.
    internal sealed class ProjectileTrailPath
    {
        private const int Capacity = 128;
        private readonly Vector2[] points = new Vector2[Capacity];
        private readonly float[] lengths = new float[Capacity];
        private readonly Vector2[] tangents = new Vector2[Capacity];
        private int head;
        private int segments;
        private int straightSegments;
        private float straightLength;
        private Vector2 straightDirection;

        public void Reset(Vector2 position)
        {
            head = segments = straightSegments = 0;
            points[head] = position;
            straightLength = 0f;
            straightDirection = Vector2.zero;
            tangents[head] = Vector2.zero;
        }

        public void Record(Vector2 position)
        {
            Vector2 step = position - points[head];
            float length = step.magnitude;
            if (length < 0.0001f) return;

            Vector2 direction = step / length;
            // 각 구간의 접선은 기록할 때 한 번만 계산하고 모든 단면에서 공유합니다.
            Vector2 tangent = (tangents[head] + direction).normalized;
            tangents[head] = tangent.sqrMagnitude < 0.001f ? direction : tangent;
            head = (head + 1) % Capacity;
            points[head] = position;
            lengths[head] = length;
            tangents[head] = direction;
            segments = Mathf.Min(segments + 1, Capacity - 1);
            if (Vector2.Dot(straightDirection, direction) < 0.99999f)
            {
                straightLength = 0f;
                straightSegments = 0;
                straightDirection = direction;
            }
            straightLength += length;
            straightSegments = Mathf.Min(straightSegments + 1, segments);
        }

        public bool IsCurved(float distance)
        {
            return straightSegments < segments && straightLength < distance;
        }

        // 인접 구간의 방향을 보간해 경계에서도 꼬리의 단면이 부드럽게 회전합니다.
        public Vector2 Sample(float distance, out Vector2 forward)
        {
            int index = head;
            for (int i = 0; i < segments; i++)
            {
                int older = (index + Capacity - 1) % Capacity;
                float length = lengths[index];
                if (distance <= length)
                {
                    Vector2 direction = (points[index] - points[older]) / length;
                    Vector2 start = tangents[index];
                    Vector2 end = tangents[older];
                    float t = distance / length;
                    float u = 1f - t;
                    Vector2 position = Vector2.Lerp(points[index], points[older], t)
                        + length * t * u * (u * (direction - start) + t * (end - direction));
                    forward = Vector2.Lerp(start, end, t).normalized;
                    return position;
                }
                distance -= length;
                index = older;
            }

            // 경로가 짧은 발사 직후에는 최초 진행 방향으로 연장합니다.
            forward = tangents[index];
            return points[index] - forward * distance;
        }
    }
}
