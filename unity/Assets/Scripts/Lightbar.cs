using System.Collections.Generic;
using UnityEngine;

namespace Elosta
{
    // 1.1: the roof bar of his Egyptian police car flashes blue and red in turn, so a chasing
    // car is seen as well as heard. The bar's two halves are separate meshes in his model
    // (Police_Lightbar_Blue / Police_Lightbar_Red); each gets its own material copy here.
    public class Lightbar : MonoBehaviour
    {
        readonly List<Material> blue = new List<Material>(), red = new List<Material>();
        Color blueOn = new Color(0.1f, 0.35f, 3.2f);
        Color redOn = new Color(3.2f, 0.12f, 0.12f);
        float t;

        void Start()
        {
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                string n = r.transform.name.ToLowerInvariant();
                List<Material> into = n.Contains("lightbar_blue") ? blue : n.Contains("lightbar_red") ? red : null;
                if (into == null) continue;
                foreach (var m in r.materials) { m.EnableKeyword("_EMISSION"); into.Add(m); }
            }
            t = Random.value;
        }

        static void Set(List<Material> ms, Color c)
        {
            foreach (var m in ms)
            {
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", c);
                if (m.HasProperty("emissiveFactor")) m.SetColor("emissiveFactor", c);
            }
        }

        void Update()
        {
            t += Time.deltaTime;
            // two quick blinks blue, then two red, about 1.4 times a second
            float ph = (t * 1.4f) % 1f;
            bool b = ph < 0.5f && (ph % 0.25f) < 0.14f;
            bool rr = ph >= 0.5f && (ph % 0.25f) < 0.14f;
            Set(blue, b ? blueOn : blueOn * 0.06f);
            Set(red, rr ? redOn : redOn * 0.06f);
        }
    }
}
