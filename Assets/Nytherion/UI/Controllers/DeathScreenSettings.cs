using TMPro;
using UnityEngine;

namespace Nytherion.UI.Controllers
{
    [CreateAssetMenu(menuName = "Nytherion/UI/Death Screen Settings")]
    public sealed class DeathScreenSettings : ScriptableObject
    {
        public TMP_FontAsset font;
        [Min(0f)] public float fadeDuration = 0.35f;
    }
}
