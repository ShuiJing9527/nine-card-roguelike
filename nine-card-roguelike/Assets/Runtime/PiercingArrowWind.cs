using System.Collections.Generic;
using UnityEngine;

namespace Qiling
{
    public sealed class PiercingArrowWind : MonoBehaviour
    {
        const int Steps = 30;
        const int Edges = 5;
        const int StripCount = 6;
        const float ScatterTime = .20f;
        const float Turn = 2 * Mathf.PI;

        [SerializeField] SpriteRenderer arrow;
        [SerializeField] SpriteRenderer trail;
        [SerializeField] Material windMaterial;

        readonly Vector3[] vertices = new Vector3[StripCount * (Steps + 1) * Edges];
        readonly Color[] colors = new Color[StripCount * (Steps + 1) * Edges];
        readonly List<int> frontTriangles = new();
        readonly List<int> rearTriangles = new();
        Mesh front, rear;
        Transform cameraView;
        Vector3 axis, side, towardCamera;
        float flightAge, impactAge;
        bool scattering;

        void Awake()
        {
            front = CreateLayer("Wind in front of shaft", 1);
            rear = CreateLayer("Wind behind shaft", -1);
            cameraView = Camera.main != null ? Camera.main.transform : null;
        }

        Mesh CreateLayer(string name, int order)
        {
            var layer = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            layer.layer = arrow.gameObject.layer;
            layer.transform.SetParent(transform, false);
            var renderer = layer.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = windMaterial;
            renderer.sortingLayerID = arrow.sortingLayerID;
            renderer.sortingOrder = arrow.sortingOrder + order;
            var mesh = new Mesh { name = name };
            mesh.MarkDynamic();
            layer.GetComponent<MeshFilter>().sharedMesh = mesh;
            return mesh;
        }

        public void Fly(float seconds, Vector3 flightDirection)
        {
            flightAge = seconds;
            axis = flightDirection.sqrMagnitude > .000001f ? flightDirection.normalized : transform.right;
            var viewDirection = cameraView != null ? -cameraView.forward : -transform.forward;
            towardCamera = Vector3.ProjectOnPlane(viewDirection, axis).normalized;
            if (towardCamera == Vector3.zero) towardCamera = -transform.forward;
            side = Vector3.Cross(axis, towardCamera).normalized;
            Draw(0);
        }

        public void Scatter()
        {
            arrow.enabled = false;
            trail.enabled = false;
            scattering = true;
            impactAge = 0;
            Draw(0);
            Destroy(gameObject, ScatterTime + .05f);
        }

        void LateUpdate()
        {
            if (!scattering) return;
            impactAge += Time.unscaledDeltaTime;
            Draw(Mathf.Clamp01(impactAge / ScatterTime));
        }

        void Draw(float scatter)
        {
            frontTriangles.Clear();
            rearTriangles.Clear();
            float opacity = Mathf.SmoothStep(0, 1, flightAge / .045f) * (1 - scatter) * (1 - scatter);
            DrawHelix(opacity, scatter);
            DrawTipPressure(opacity);
            Upload(front, frontTriangles);
            Upload(rear, rearTriangles);
        }

        void DrawHelix(float opacity, float scatter)
        {
            Vector3 origin = transform.TransformPoint(new Vector3(-.43f, .018f, 0));
            float elapsed = flightAge + impactAge * .24f;
            for (int strip = 0; strip < 2; strip++)
            {
                float phase = strip * Mathf.PI + .65f;
                float splay = Mathf.Sign(Mathf.Cos(phase - Turn * flightAge * 5.8f));
                for (int step = 0; step <= Steps; step++)
                {
                    float u = step / (float)Steps;
                    float angle = phase + Turn * (1.04f * u - elapsed * 5.8f);
                    float depth = Mathf.Sin(angle);
                    float near = .5f + .5f * depth;
                    float radius = Mathf.Lerp(.21f, .075f, Mathf.SmoothStep(0, 1, u));
                    float spread = scattering ? splay * Mathf.SmoothStep(0, .49f, scatter) * (.7f + .3f * u) : 0;
                    Vector3 center = origin - axis * (u * 1.13f)
                        + side * (Mathf.Cos(angle) * radius + spread)
                        + towardCamera * (depth * radius);
                    float taper = Taper(u, .15f, .38f);
                    float width = Mathf.Lerp(.027f, .046f, near) * taper;
                    float alpha = opacity * taper * Mathf.Lerp(.41f, .88f, near);
                    var tint = Color.Lerp(new Color(.16f, .75f, .77f), new Color(.88f, 1f, .98f), near);
                    float midDepth = Mathf.Sin(angle + Turn * 1.04f / (2 * Steps));
                    AddRow(strip, step, transform.InverseTransformPoint(center),
                        transform.InverseTransformVector(side * width), tint, alpha,
                        midDepth > 0 ? frontTriangles : rearTriangles);
                }
            }
        }

        void DrawTipPressure(float opacity)
        {
            // The pressure arcs follow the arrow sprite's heading and never use the helix phase.
            for (int strip = 2; strip < StripCount; strip++)
            {
                float sign = strip % 2 == 0 ? 1 : -1;
                bool outer = strip >= 4;
                for (int step = 0; step <= Steps; step++)
                {
                    float u = step / (float)Steps;
                    const float shoulder = .41f;
                    float approach = Mathf.Clamp01(u / shoulder);
                    float open = 1 - (1 - approach) * (1 - approach);
                    float curl = Mathf.SmoothStep(0, 1, (u - shoulder) / (1 - shoulder));
                    float offset = Mathf.Lerp(.055f, outer ? .385f : .31f, open);
                    offset = Mathf.Lerp(offset, outer ? .16f : .12f, curl);
                    var center = new Vector3(
                        -.034f - u * (outer ? .89f : .97f),
                        .018f + sign * offset,
                        0);
                    float taper = Taper(u, .13f, .56f);
                    float width = taper * (outer ? .029f : .047f);
                    var tint = outer ? new Color(.19f, .80f, .84f) : new Color(.89f, 1f, .98f);
                    float shoulderAccent = Mathf.SmoothStep(0, 1, (u - .14f) / .19f)
                        * (1 - Mathf.SmoothStep(0, 1, (u - .49f) / .24f));
                    var cyan = outer ? new Color(.08f, .64f, .71f) : new Color(.13f, .72f, .79f);
                    tint = Color.Lerp(tint, cyan, shoulderAccent * (outer ? .58f : .82f));
                    AddRow(strip, step, center, Vector3.up * width, tint,
                        opacity * taper * (outer ? .72f : .98f), frontTriangles);
                }
            }
        }

        static float Taper(float u, float rise, float fall) =>
            Mathf.SmoothStep(0, 1, u / rise) * Mathf.SmoothStep(0, 1, (1 - u) / fall);

        void AddRow(int strip, int step, Vector3 center, Vector3 halfWidth, Color tint, float alpha, List<int> triangles)
        {
            int row = (strip * (Steps + 1) + step) * Edges;
            for (int edge = 0; edge < Edges; edge++)
            {
                float across = (edge - 2) * .5f;
                vertices[row + edge] = center + across * halfWidth;
                tint.a = alpha * (1 - Mathf.Abs(across));
                colors[row + edge] = tint;
            }
            if (step == Steps) return;
            for (int edge = 0; edge < Edges - 1; edge++)
            {
                int a = row + edge, b = a + Edges;
                triangles.Add(a); triangles.Add(b); triangles.Add(a + 1);
                triangles.Add(a + 1); triangles.Add(b); triangles.Add(b + 1);
            }
        }

        void Upload(Mesh mesh, List<int> triangles)
        {
            mesh.vertices = vertices;
            mesh.colors = colors;
            mesh.SetTriangles(triangles, 0);
        }

        void OnDestroy()
        {
            Destroy(front);
            Destroy(rear);
        }
    }
}
