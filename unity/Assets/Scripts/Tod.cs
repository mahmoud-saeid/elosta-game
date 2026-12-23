using System.Collections.Generic;
using UnityEngine;

namespace Elosta
{
    // Port of main.gd's _tod_apply: the sun rides an arc across the day, the fog and
    // ambient follow it, and the street lamps come on when the light drops.
    public class Tod : MonoBehaviour
    {
        public Light sun;
        public Material skyDay, skyNight;
        public float tod = 0.33f;
        // his cycle numbers are Godot numbers, tuned in gamma space. Linear colour plus the ACES
        // tonemap turns the same 0.88 sun into a dark street, so the gain lifts his curve without
        // touching its shape: the arc, the dusk colour and the lamp threshold all still his.
        // 1.1: more sun and less fill, so the day has real light and shade (his reference shots from
        // a phone game read as a low sun with clear shadows, ours as an even grey haze).
        public float sunGain = 2.25f;
        public float ambientGain = 1.0f;
        // his arc runs nearly along the street, so every shadow fell along the facades and the road
        // got none. Turning the whole arc this far off the axis puts building shadow across the road
        // without changing its shape.
        public float sunAzimuth = 90f;
        public bool fixedTod;
        // The ambient light used to come from the spherical-harmonics probe baked from the sky. On
        // the phone that probe came out as pure red (shadowed road, trees and walkers all (76,0,0)
        // whatever their colour), so the ambient is three plain colours instead: sky, horizon and
        // ground. They are the sky panorama's own tones, and the same code runs in the CI frame.
        public bool trilight = true;
        // Warmer and less blue than the first pass. The old values (sky 0.50/0.60/0.78) filled every
        // shadow with a cold grey-blue that turned the ficus canopies grey on the phone; these keep
        // red at or above blue in the bounce light, so foliage stays green. The street is ochre,
        // sand and warm stone, so a warm bounce is also the more faithful guess.
        public Color ambSky = new Color(0.60f, 0.62f, 0.64f);
        public Color ambEq = new Color(0.54f, 0.52f, 0.44f);
        public Color ambGround = new Color(0.30f, 0.26f, 0.20f);
        public List<Light> lamps = new List<Light>();
        public List<float> lampBase = new List<float>();

        bool nightSkyOn;
        static readonly float[] AdhanAt = { 0.21f, 0.51f, 0.64f, 0.74f, 0.83f };
        static readonly string[] AdhanName = { "الفجر", "الظهر", "العصر", "المغرب", "العشا" };
        static bool logged;
        ReflectionProbe probe;

        void Start()
        {
            probe = FindFirstObjectByType<ReflectionProbe>();
            if (Application.isEditor)
            {
                var sh = RenderSettings.ambientProbe;
                var dirs = new Vector3[] { Vector3.up, Vector3.forward, Vector3.back, Vector3.left, Vector3.right, Vector3.down };
                var cols = new Color[6];
                sh.Evaluate(dirs, cols);
                Debug.Log("AMBPROBE up=" + cols[0] + " fwd=" + cols[1] + " back=" + cols[2] + " left=" + cols[3] + " right=" + cols[4] + " down=" + cols[5] + " int=" + RenderSettings.ambientIntensity);
            }
            Apply();
            RefreshProbe();
        }

        // the sky changed, so the reflections of it change too; one render, not a per-frame cost
        void RefreshProbe()
        {
            if (probe == null) return;
            probe.RenderProbe();
        }

        void Update()
        {
            if (fixedTod) return;
            float before = tod;
            tod = Mathf.Repeat(tod + Time.deltaTime / 900f, 1f);
            if (Mathf.Abs(tod - before) > 0.0004f)
            {
                Apply();
                // The call to prayer: his maghrib at 0.74, and now the dawn, noon, afternoon and night
                // prayers too, as a Cairo day is heard (each once as the day passes it).
                for (int i = 0; i < AdhanAt.Length; i++)
                {
                    if (before < AdhanAt[i] && tod >= AdhanAt[i])
                    {
                        Sfx.Adhan();
                        var gr = FindFirstObjectByType<GameRoot>();
                        if (gr != null) gr.Toast("الأذان — " + AdhanName[i], "المدينة");
                    }
                }
            }
        }

        public void Apply()
        {
            float elev = Mathf.Sin((tod - 0.25f) * Mathf.PI * 2f);
            float day = Mathf.Clamp(elev * 1.8f + 0.30f, 0f, 1f);
            float dusk = Mathf.Clamp(1f - Mathf.Abs(elev) * 5f, 0f, 1f);
            float night = Mathf.Clamp(-elev * 2.2f, 0f, 1f);

            if (sun != null)
            {
                // At night (and at dawn and dusk) the light stood 6 degrees over the horizon. That
                // threw every building's shadow 100 m across the road in stair steps, and the light
                // grazing the flat asphalt striped it with shadow acne. The moon stands high now,
                // and the low sun never drops under 16 degrees.
                // 1.2: 14.5 degrees (was 16; the test holds it at 14 or more against shadow acne) at sunrise and sunset, for longer evening shadows
                float sx = -Mathf.Lerp(Mathf.Lerp(14.5f, 66f, Mathf.Clamp(elev, 0f, 1f)), 50f, night);
                float sy = -28f - 55f * (tod - 0.5f) + sunAzimuth;
                var gq = Quaternion.Euler(0f, sy, 0f) * Quaternion.Euler(sx, 0f, 0f);
                Vector3 gdir = gq * new Vector3(0f, 0f, -1f);
                sun.transform.rotation = Quaternion.LookRotation(new Vector3(gdir.x, gdir.y, -gdir.z));
                // a low sun is golden and a high one near white
                var cDay = Color.Lerp(new Color(1f, 0.80f, 0.58f), new Color(1f, 0.93f, 0.82f), Mathf.Clamp01(elev * 1.6f));
                var cDusk = new Color(1f, 0.55f, 0.26f);
                var cNight = new Color(0.55f, 0.66f, 0.92f);
                sun.color = Color.Lerp(Color.Lerp(cDay, cDusk, dusk), cNight, night);
                sun.intensity = Mathf.Lerp(0.34f, 0.88f, day) * sunGain;
                sun.shadowBias = 0.12f;
                // Moonlight throws faint shadows; at full strength the moon's shadow edges showed
                // as stepped dark bands across the lamp-lit asphalt.
                sun.shadowStrength = Mathf.Lerp(0.95f, 0.3f, night);
                sun.shadowNormalBias = 0.8f;
            }

            RenderSettings.ambientIntensity = Mathf.Lerp(0.50f, 0.66f, day) * ambientGain;
            if (trilight)
            {
                float ai = RenderSettings.ambientIntensity;
                // his night took the bounce light down to 30 %, which on a phone is black. A city
                // night is lit from below by the street, so it keeps 72 % with a cool moonlit cast;
                // the lamps and shops (NightLights) add the warm light on top.
                float nm = Mathf.Lerp(1f, 0.72f, night);
                var nt = Color.Lerp(Color.white, new Color(0.55f, 0.68f, 1f), night);
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = ambSky * (ai * nm) * nt;
                RenderSettings.ambientEquatorColor = ambEq * (ai * nm) * nt;
                RenderSettings.ambientGroundColor = ambGround * (ai * nm) * nt;
            }
            // 1.1: the dusk haze was a strong orange that, mixed toward the night blue, made a
            // brown wall at the end of the street; it is a soft rose now and the night a bluer grey
            RenderSettings.fogColor = Color.Lerp(
                Color.Lerp(new Color(0.84f, 0.82f, 0.76f), new Color(0.82f, 0.62f, 0.56f), dusk),
                new Color(0.10f, 0.12f, 0.20f), night);
            // his main.gd 552: lerpf(0.0035, 0.0050, night). The port had less than half of it, and
            // with thin fog the end of the street and the edge of the world were visible where his
            // build hides them in haze.
            // 1.1: the day haze a little thinner, so the street keeps its colour and contrast
            RenderSettings.fogDensity = Mathf.Lerp(0.0012f, 0.0050f, night);

            if (!logged)
            {
                logged = true;
                Debug.Log("TOD sun=" + (sun != null ? sun.intensity : -1f) + " amb=" + RenderSettings.ambientIntensity
                    + " fog=" + RenderSettings.fogDensity + " fogcol=" + RenderSettings.fogColor
                    + " sky=" + (RenderSettings.skybox != null ? RenderSettings.skybox.name : "null")
                    + " skyexp=" + (RenderSettings.skybox != null && RenderSettings.skybox.HasProperty("_Exposure") ? RenderSettings.skybox.GetFloat("_Exposure") : -1f));
            }
            bool wantNight = night > 0.45f;
            if (skyDay != null && skyNight != null && wantNight != nightSkyOn)
            {
                RenderSettings.skybox = wantNight ? skyNight : skyDay;
                nightSkyOn = wantNight;
                DynamicGI.UpdateEnvironment();
                RefreshProbe();
            }

            var nl = GetComponent<NightLights>();
            if (nl == null) nl = gameObject.AddComponent<NightLights>();
            nl.Set(night);
            NileLife.SetLight(sun, day, dusk, night);

            for (int i = 0; i < lamps.Count && i < lampBase.Count; i++)
            {
                if (lamps[i] == null) continue;
                lamps[i].intensity = Mathf.Lerp(0f, lampBase[i] * 1.5f, Mathf.Clamp01(1f - day * 1.6f));
            }
        }
    }
}
