using UnityEngine;
namespace LightLimit
{
    [CreateAssetMenu(menuName = "LightLimit/Visuals")]
    public sealed class VisualConfig : ScriptableObject
    {
        public int stars = 110, dustParticles = 270, reducedParticles = 90;
        public float evolutionSeconds = 2f, waveSeconds = .8f, numberSeconds = .9f;
        public int normalFrameRate = 60, reducedFrameRate = 30;
    }
}
