// R40 showcase: drive painted window-pane glow from the game night strength.
using UnityEngine;

public class R40WindowGlow : MonoBehaviour
{
    private Material[] mats;

    public void Init(System.Collections.Generic.List<Material> glassMaterials)
    {
        mats = glassMaterials.ToArray();
    }

    private void Update()
    {
        if (mats == null) return;
        float glow = Mathf.Clamp01((WindowGlow.GlobalStrength - 0.5f) / 0.5f);
        foreach (Material m in mats) m.SetFloat("_Glow", glow);
    }
}
