using UnityEngine;

// Materials used by BossVFX (Resources/BossVFXAssets.asset).
[CreateAssetMenu(menuName = "Relics/Boss/VFX Assets", fileName = "BossVFXAssets")]
public class BossVFXAssets : ScriptableObject
{
    public Material glow;   // additive (fire, sparks, rings, trails)
    public Material dust;   // alpha blended (dust clouds)
}
