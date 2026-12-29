using UnityEngine;

namespace Hearthstone
{
    /// <summary>The glowing circle around a hub. It follows the ground, floors and stairs.</summary>
    internal class HubRing : MonoBehaviour
    {
        private const int Points = 96;
        private const float Width = 0.35f;

        private static readonly Color Glow = new Color(0.25f, 0.7f, 1f);
        private static Material s_material;

        private readonly Vector3[] m_points = new Vector3[Points];
        private readonly float[] m_heights = new float[Points];
        private LineRenderer m_line;
        private Vector3 m_drawnAt;
        private float m_drawnRadius;
        private float m_nextUpdate;
        private float m_strength = 1f;

        internal bool Bright { get; set; }

        /// <summary>Null if nothing can be drawn, for example on a dedicated server.</summary>
        internal static HubRing Create()
        {
            var material = GetMaterial();
            if (!material)
                return null;

            // Not a child of the hub, so the game's building highlight leaves it alone.
            var ring = new GameObject("HS_HubRing").AddComponent<HubRing>();

            // Lies flat instead of turning towards the camera.
            ring.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var line = ring.gameObject.AddComponent<LineRenderer>();
            line.sharedMaterial = material;
            line.alignment = LineAlignment.TransformZ;
            line.useWorldSpace = true;
            line.loop = true;
            line.positionCount = Points;
            line.widthMultiplier = Width;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            ring.m_line = line;
            return ring;
        }

        /// <summary>Called every frame by the hub.</summary>
        internal void Draw(Vector3 center, float radius)
        {
            // Now and then is enough for a hub that stands still, in case someone builds or digs there.
            if (Time.time >= m_nextUpdate || center != m_drawnAt || radius != m_drawnRadius)
            {
                m_drawnAt = center;
                m_drawnRadius = radius;
                m_nextUpdate = Time.time + 2f;
                Place(center, radius);
            }

            m_strength = Mathf.MoveTowards(m_strength, Bright ? 2f : 1f, Time.deltaTime * 3f);
            var pulse = 1f + 0.15f * Mathf.Sin(Time.time * (Bright ? 6f : 1.5f));
            var color = Glow * (m_strength * pulse);
            color.a = Mathf.Clamp01(0.6f * m_strength * pulse);
            m_line.startColor = m_line.endColor = color;
        }

        private void Place(Vector3 center, float radius)
        {
            var mask = LayerMask.GetMask("Default", "static_solid", "Default_small", "piece", "terrain");
            for (var i = 0; i < Points; i++)
            {
                var angle = i * Mathf.PI * 2f / Points;
                var direction = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));

                // The line has a width, so it must clear the ground on both sides too.
                m_heights[i] = Mathf.Max(
                    GetHeight(center, center + direction * radius, mask),
                    GetHeight(center, center + direction * (radius - Width / 2f), mask),
                    GetHeight(center, center + direction * (radius + Width / 2f), mask));
                m_points[i] = center + direction * radius;
            }

            // Bumps between two points would cut through the line, so go by the highest neighbor.
            for (var i = 0; i < Points; i++)
            {
                m_points[i].y = 0.1f + Mathf.Max(m_heights[i],
                    m_heights[(i + 1) % Points], m_heights[(i + Points - 1) % Points]);
            }

            m_line.SetPositions(m_points);
        }

        private static float GetHeight(Vector3 center, Vector3 point, int mask)
        {
            // Starts just above the hub's base, so a ceiling or roof doesn't catch it.
            var height = Physics.Raycast(point + Vector3.up, Vector3.down, out var hit, 4f, mask) ? hit.point.y : center.y;

            // Rising ground can be higher than that.
            if (ZoneSystem.instance && ZoneSystem.instance.GetGroundHeight(point, out var ground)
                && ground > height && ground < center.y + 4f)
                height = ground;

            return height;
        }

        private static Material GetMaterial()
        {
            if (s_material || Jotunn.Managers.GUIManager.IsHeadless())
                return s_material;

            var shader = Shader.Find("Sprites/Default");
            if (!shader)
                return null;

            // A thin bright line that fades out softly on both sides.
            const int size = 64;
            var texture = new Texture2D(1, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (var y = 0; y < size; y++)
            {
                var distance = Mathf.Abs((y + 0.5f) / size * 2f - 1f);
                var core = Mathf.Clamp01(1f - distance * 5f);
                var halo = (1f - distance) * (1f - distance) * 0.6f;
                texture.SetPixel(0, y, new Color(1f, 1f, 1f, Mathf.Clamp01(core + halo)));
            }
            texture.Apply();

            // Brighter than white, so the game's bloom makes it glow.
            return s_material = new Material(shader) { mainTexture = texture, color = new Color(2.5f, 2.5f, 2.5f, 1f) };
        }
    }
}
