using UnityEngine;

namespace MobileUIR5
{
    // LateUpdate hook: re-sync placement preview after camera moves.
    public class R5PlacementLate : MonoBehaviour
    {
        public R5PlacementUi owner;

        private void LateUpdate()
        {
            if (owner != null) owner.LateTick();
        }
    }
}
