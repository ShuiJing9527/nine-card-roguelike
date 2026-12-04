using System;
using UnityEngine;

namespace Qiling
{
    [CreateAssetMenu(menuName = "器灵战斗/纸片逐帧动画")]
    public sealed class PaperSpriteBook : ScriptableObject
    {
        [Serializable]
        public struct Frame
        {
            public Sprite sprite;
            [Min(.01f)] public float seconds;
        }

        [Serializable]
        public sealed class Strip
        {
            public string key;
            public Frame[] frames = Array.Empty<Frame>();
            [Tooltip("Local to the painted sprite's ground pivot, in Unity units.")]
            public Vector2 launchPoint;
            [Min(0)] public float releaseTime;
            [Min(0)] public float landingTime;
            public bool holdFinal;

            public float Duration
            {
                get
                {
                    float total = 0;
                    foreach (var frame in frames) total += Mathf.Max(.01f, frame.seconds);
                    return total;
                }
            }

            public Sprite At(float time, bool loop = false)
            {
                if (frames.Length == 0) return null;
                time = loop ? Mathf.Repeat(time, Duration) : Mathf.Max(0, time);
                foreach (var frame in frames)
                {
                    time -= Mathf.Max(.01f, frame.seconds);
                    if (time < 0) return frame.sprite;
                }
                return frames[frames.Length - 1].sprite;
            }
        }

        public Strip[] strips = Array.Empty<Strip>();
        public Strip Find(string key) => Array.Find(strips, strip => strip.key == key);
    }
}
