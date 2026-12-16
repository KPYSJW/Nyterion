using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Nytherion.GamePlay.Rendering
{
    // A common outer group lets the renderer's existing Y-axis sort compare ground anchors.
    // Internal sprite, weapon and effect orders are left intact.
    [DisallowMultipleComponent, DefaultExecutionOrder(-100)]
    public sealed class GroundDepthSorting : MonoBehaviour
    {
        public const int WorldOrder = 5;
        private SpriteRenderer body;
        private Collider2D groundCollider;
        private bool useRootAsFoot;
        private float footOffset;
        private bool anchorInitialized;
        private Transform depthRoot;
        private SortingGroup outerGroup;
        private bool changingParent;

        public SortingGroup OuterGroup => outerGroup;

        public static GroundDepthSorting Attach(GameObject owner, SpriteRenderer renderer = null,
            Collider2D collider = null, bool rootIsFoot = false)
        {
            var sorting = owner.GetComponent<GroundDepthSorting>();
            if (sorting == null) sorting = owner.AddComponent<GroundDepthSorting>();
            sorting.body = renderer;
            sorting.groundCollider = collider;
            sorting.useRootAsFoot = rootIsFoot;
            sorting.anchorInitialized = false;
            return sorting;
        }

        public static Transform LogicalParent(Transform owner)
        {
            if (owner == null) return null;
            var sorting = owner.GetComponent<GroundDepthSorting>();
            return sorting != null && sorting.depthRoot != null && owner.parent == sorting.depthRoot
                ? sorting.depthRoot.parent : owner.parent;
        }

        private void InitializeAnchor()
        {
            if (body == null)
            {
                float area = -1f;
                foreach (var candidate in GetComponentsInChildren<SpriteRenderer>())
                {
                    if (candidate.sprite == null || !candidate.enabled) continue;
                    float size = candidate.bounds.size.x * candidate.bounds.size.y;
                    if (size > area) { body = candidate; area = size; }
                }
            }
            if (!useRootAsFoot && groundCollider == null)
            {
                foreach (var candidate in GetComponents<Collider2D>())
                    if (!candidate.isTrigger) { groundCollider = candidate; break; }
            }
            footOffset = useRootAsFoot ? 0f : groundCollider != null && groundCollider.enabled &&
                groundCollider.gameObject.activeInHierarchy
                ? groundCollider.bounds.min.y - transform.position.y
                : body != null ? body.bounds.min.y - transform.position.y : 0f;
            anchorInitialized = true;
        }

        private void LateUpdate()
        {
            if (!anchorInitialized) InitializeAnchor();
            if (body == null) return;
            // Colliders give a stable contact point while animation changes sprite bounds.
            // Preserve the last offset when dash/death temporarily disables the body collider.
            if (!useRootAsFoot && groundCollider != null && groundCollider.enabled &&
                groundCollider.gameObject.activeInHierarchy)
                footOffset = groundCollider.bounds.min.y - transform.position.y;
            Vector3 anchor = transform.position + Vector3.up * footOffset;
            if (depthRoot == null) CreateGroup(anchor);
            if (depthRoot == null) return;
            if ((depthRoot.position - anchor).sqrMagnitude < 0.000001f) return;
            Vector3 position = transform.position;
            // Moving the visual group must not move the actor, its physics body or descendants.
            depthRoot.position = anchor;
            transform.position = position;
        }

        private void CreateGroup(Vector3 anchor)
        {
            var root = new GameObject("[Depth] " + gameObject.name);
            root.layer = gameObject.layer;
            if (gameObject.scene.IsValid() && gameObject.scene.isLoaded)
                SceneManager.MoveGameObjectToScene(root, gameObject.scene);
            depthRoot = root.transform;
            depthRoot.SetParent(transform.parent, false);
            depthRoot.position = anchor;
            outerGroup = root.AddComponent<SortingGroup>();
            outerGroup.sortingLayerID = body.sortingLayerID;
            outerGroup.sortingOrder = WorldOrder;
            changingParent = true;
            transform.SetParent(depthRoot, true);
            changingParent = false;
        }

        private void OnTransformParentChanged()
        {
            if (changingParent || depthRoot == null || transform.parent == depthRoot) return;
            // Pools and room containers may reparent the original object. Drop the empty
            // old group and create a new group under the new logical parent on the next frame.
            ReleaseGroup();
        }

        private void OnEnable()
        {
            anchorInitialized = false;
            if (outerGroup != null) outerGroup.enabled = true;
        }

        private void OnDisable()
        {
            if (outerGroup != null) outerGroup.enabled = false;
        }

        private void OnDestroy() => ReleaseGroup();

        private void ReleaseGroup()
        {
            if (outerGroup != null) outerGroup.enabled = false;
            if (depthRoot != null) Destroy(depthRoot.gameObject);
            depthRoot = null;
            outerGroup = null;
        }
    }
}
