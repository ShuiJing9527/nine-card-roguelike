using System;
using UnityEngine;

namespace Qiling
{
    public sealed class RainbowPaperPhase : MonoBehaviour
    {
        public enum Flow { Glint, Expand, Gather }

        [Serializable]
        public struct Phase
        {
            public string title;
            public Color wash, portraitTint;
            [Range(0, 1)] public float strength;
            public Flow flow;
        }

        [SerializeField] SpriteRenderer paper;
        [SerializeField] Phase[] phases = Array.Empty<Phase>();
        [SerializeField, Min(.05f)] float transitionDuration = .60f;
        static readonly int PhaseTint = Shader.PropertyToID("_PhaseTint");
        static readonly int PhaseSignal = Shader.PropertyToID("_PhaseSignal");
        static readonly int PhaseStrength = Shader.PropertyToID("_PhaseStrength");
        MaterialPropertyBlock properties;
        int current = -1;
        float changedAt;
        float sweep = -1;
        Color oldColor, activeColor;
        float oldStrength, activeStrength;

        public bool Transitioning => current >= 0 && Time.unscaledTime < changedAt + transitionDuration;
        public Color PortraitTint => current >= 0 ? phases[current].portraitTint : Color.white;
        public float ChargeLevel { get; private set; }

        public void SetPhase(int phase, bool immediate = false)
        {
            if (phase < 0 || phase >= phases.Length || phase == current) return;
            oldColor = current >= 0 && !immediate ? activeColor : phases[phase].wash;
            oldStrength = current >= 0 && !immediate ? activeStrength : phases[phase].strength;
            current = phase;
            changedAt = immediate ? Time.unscaledTime - transitionDuration : Time.unscaledTime;
            Update();
        }

        public void Charge(float amount) => ChargeLevel = amount;
        public void Sweep(float progress) => sweep = progress;

        void Update()
        {
            if (paper == null || current < 0) return;
            Phase phase = phases[current];
            float t = Mathf.Clamp01((Time.unscaledTime - changedAt) / transitionDuration);
            activeColor = Color.Lerp(oldColor, phase.wash, Mathf.SmoothStep(0, 1, t));
            activeStrength = Mathf.Lerp(oldStrength, phase.strength, t);
            properties ??= new MaterialPropertyBlock();
            paper.GetPropertyBlock(properties);
            properties.SetColor(PhaseTint, activeColor);
            properties.SetFloat(PhaseStrength, activeStrength);
            properties.SetVector(PhaseSignal, new Vector4(t, (float)phase.flow, ChargeLevel, sweep));
            paper.SetPropertyBlock(properties);
        }
    }
}
