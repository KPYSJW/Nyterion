using UnityEngine;

namespace Nytherion.GamePlay.Dungeon
{
    /// <summary>Authored chest position relative to the boss room prefab, independent of its entrance.</summary>
    [DisallowMultipleComponent]
    public sealed class BossRewardSpawnPoint : MonoBehaviour
    {
        private void OnDrawGizmos()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireCube(transform.position, Vector3.one * 0.6f);
        }
    }
}
