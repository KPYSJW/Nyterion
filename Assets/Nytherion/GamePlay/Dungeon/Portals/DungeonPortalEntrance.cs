using Nytherion.Core.Enums;
using UnityEngine;

namespace Nytherion.GamePlay.Dungeon
{
    /// <summary>Connects a dungeon entrance to the existing interaction key and prompt.</summary>
    [RequireComponent(typeof(CircleCollider2D))]
    public class DungeonPortalEntrance : MonoBehaviour, IConditionalInteractable
    {
        private PortalTileController controller;
        private Vector3Int portalCell;

        public InteractableType Type => InteractableType.None;

        public void Initialize(PortalTileController owner, Vector3Int cell)
        {
            controller = owner;
            portalCell = cell;
        }

        public bool CanInteract(Transform interactor)
        {
            return isActiveAndEnabled && controller != null &&
                controller.CanInteractWithPortal(portalCell, interactor);
        }

        public void Interact()
        {
            if (isActiveAndEnabled && controller != null)
                controller.InteractWithPortal(portalCell);
        }
    }
}
