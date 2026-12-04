using UnityEngine;

namespace Qiling
{
    public sealed class PaperSpriteLoop : MonoBehaviour
    {
        public PaperSpriteBook book;
        public string strip;
        public SpriteRenderer artwork;
        [Min(.01f)] public float speed = 1;
        public float offset;
        PaperSpriteBook.Strip frames;
        float started;

        void OnEnable()
        {
            frames = book != null ? book.Find(strip) : null;
            started = Time.unscaledTime;
            Update();
        }

        void Update()
        {
            if (frames != null && artwork != null)
                artwork.sprite = frames.At(offset + (Time.unscaledTime - started) * speed, true);
        }
    }
}
