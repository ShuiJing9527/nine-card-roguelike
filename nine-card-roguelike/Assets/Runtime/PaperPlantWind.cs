using UnityEngine;

namespace Qiling
{
    public sealed class PaperPlantWind : MonoBehaviour
    {
        [SerializeField, Min(0)] float degrees = 3;
        [SerializeField, Min(.1f)] float period = 4.2f;
        [SerializeField] float phase;
        [SerializeField] SpriteRenderer bendingPlant;
        [SerializeField, Min(0)] float tipTravel;
        static readonly int TipBend = Shader.PropertyToID("_TipBend");
        MaterialPropertyBlock bendProperties;
        Quaternion rest;

        void Awake() => rest = transform.localRotation;

        void Update()
        {
            float cycle = Time.unscaledTime * Mathf.PI * 2 / period;
            float sharedGust = Mathf.Sin(Time.unscaledTime * 1.25f - .15f) * .37f;
            float localGust = .49f * Mathf.Sin(cycle + phase) + .14f * Mathf.Sin(2 * cycle + phase);
            float gust = .36f + sharedGust + localGust;
            transform.localRotation = rest * Quaternion.Euler(0, 0, -degrees * gust);
            if (bendingPlant == null) return;
            bendProperties ??= new MaterialPropertyBlock();
            bendingPlant.GetPropertyBlock(bendProperties);
            bendProperties.SetFloat(TipBend, gust * tipTravel);
            bendingPlant.SetPropertyBlock(bendProperties);
        }
    }
}
