using System.Collections.Generic;
using Jotunn.Configs;
using Jotunn.Entities;
using Jotunn.Managers;
using UnityEngine;

namespace Hearthstone
{
    /// <summary>The buildable hub. Using a hearthstone near it takes everyone in range along.</summary>
    internal class HearthHub : MonoBehaviour, Hoverable
    {
        // Saved into worlds: renaming it deletes existing hubs.
        private const string PrefabName = "HS_HearthstoneHub";
        private const string NameToken = "$piece_hs_hub";
        private const string HoverToken = "$piece_hs_hub_hover";

        private static readonly Color GlowColor = new Color(0.25f, 0.7f, 1f);
        private static readonly List<HearthHub> Hubs = new List<HearthHub>();

        private HubRing m_ring;
        private float m_brightUntil;

        internal static void AddTranslations(CustomLocalization localization)
        {
            localization.AddTranslation(NameToken, "Hearthstone Hub");
            localization.AddTranslation(NameToken + "_desc", "Nobody has to travel alone. Use any hearthstone near it, and everyone in range comes along.");
            localization.AddTranslation(HoverToken, "Use a hearthstone here to take everyone in range along");
        }

        internal static void Register(Sprite icon)
        {
            // The ward has the right shape.
            var piece = new CustomPiece(PrefabName, "guard_stone", new PieceConfig
            {
                Name = NameToken,
                Description = NameToken + "_desc",
                PieceTable = PieceTables.Hammer,
                Category = PieceCategories.Misc,
                Usage = new[] { PieceUsages.Transport },
                CraftingStation = CraftingStations.Stonecutter,
                Icon = icon,
                Requirements = new[]
                {
                    new RequirementConfig("Grausten", 30),
                    new RequirementConfig("MoltenCore", 5)
                }
            });

            BuildModel(piece.PiecePrefab);
            piece.PiecePrefab.AddComponent<HearthHub>();
            PieceManager.Instance.AddPiece(piece);
        }

        private static void BuildModel(GameObject hub)
        {
            // Everything that makes it a ward has to go.
            DestroyImmediate(hub.GetComponent<PrivateArea>());
            foreach (var area in hub.GetComponentsInChildren<EffectArea>(true))
                DestroyImmediate(area.gameObject);
            foreach (var marker in hub.GetComponentsInChildren<CircleProjector>(true))
                DestroyImmediate(marker.gameObject);

            hub.GetComponent<Piece>().m_groundOnly = false;

            // A blue glow, so nobody mistakes it for a ward.
            var stone = hub.transform.Find("new");
            foreach (var renderer in stone.GetComponentsInChildren<MeshRenderer>(true))
            {
                var material = new Material(renderer.sharedMaterial);
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", GlowColor * 2f);
                renderer.sharedMaterial = material;
            }
            foreach (var light in hub.GetComponentsInChildren<Light>(true))
                light.color = GlowColor;
            foreach (var particles in hub.GetComponentsInChildren<ParticleSystem>(true))
            {
                var main = particles.main;

                // Only the hue changes: the ward's glow is almost transparent, and has to stay that way.
                var color = GlowColor;
                color.a = main.startColor.colorMax.a;
                main.startColor = color;
            }

            // Put the stone on a grausten plinth: 1.4 m wide, 25 cm high.
            var slab = PrefabManager.Instance.GetPrefab("Piece_grausten_floor_1x1").transform.Find("new/high");
            var plinth = new GameObject("plinth") { layer = hub.layer };
            plinth.transform.SetParent(hub.transform, false);
            plinth.transform.localPosition = Vector3.up * 0.125f;
            plinth.transform.localScale = new Vector3(1.4f, 0.5f, 1.4f);
            plinth.AddComponent<MeshFilter>().sharedMesh = slab.GetComponent<MeshFilter>().sharedMesh;
            plinth.AddComponent<MeshRenderer>().sharedMaterials = slab.GetComponent<MeshRenderer>().sharedMaterials;
            plinth.AddComponent<BoxCollider>().size = new Vector3(1f, 0.5f, 1f);

            stone.localPosition += Vector3.up * 0.22f;
            var effects = hub.transform.Find("WayEffect");
            if (effects)
                effects.localPosition += Vector3.up * 0.22f;
        }

        /// <summary>The hub whose range covers the point, or null.</summary>
        internal static HearthHub Find(Vector3 point, float extraRange = 0f)
        {
            foreach (var hub in Hubs)
            {
                if (hub.Covers(point, extraRange))
                    return hub;
            }

            return null;
        }

        internal bool Covers(Vector3 point, float extraRange)
        {
            // Matches the circle on the ground, but doesn't reach endlessly up and down.
            var range = Plugin.HubRange.Value + extraRange;
            var offset = point - transform.position;
            var height = Mathf.Abs(offset.y);
            offset.y = 0f;
            return height <= range && offset.magnitude <= range;
        }

        /// <summary>Makes the circle brighter for a moment. Call it every frame.</summary>
        internal void Highlight() => m_brightUntil = Time.time + 0.5f;

        private void Awake()
        {
            // The build preview isn't a real hub, but it shows the circle too.
            var view = GetComponent<ZNetView>();
            if (view && view.IsValid())
                Hubs.Add(this);

            m_ring = HubRing.Create();
        }

        // The game hides the build preview while there is no valid spot.
        private void OnEnable() => ShowRing(true);

        private void OnDisable() => ShowRing(false);

        private void OnDestroy()
        {
            Hubs.Remove(this);
            if (m_ring)
                Destroy(m_ring.gameObject);
        }

        private void LateUpdate()
        {
            if (!m_ring)
                return;

            m_ring.Bright = Time.time < m_brightUntil;
            m_ring.Draw(transform.position, Plugin.HubRange.Value);
        }

        private void ShowRing(bool visible)
        {
            if (m_ring)
                m_ring.gameObject.SetActive(visible);
        }

        public string GetHoverText()
        {
            Highlight();
            return Localization.instance.Localize($"{NameToken}\n{HoverToken}");
        }

        public string GetHoverName() => Localization.instance.Localize(NameToken);

        public float GetHoverOffset() => 0f;
    }
}
