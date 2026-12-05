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
        public float sunGain = 1.6f;
        public float ambientGain = 1.35f;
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
        public Color ambSky = new Color(0.50f, 0.60f, 0.78f);
        public Color ambEq = new Color(0.47f, 0.50f, 0.56f);
        public Color ambGround = new Color(0.24f, 0.22f, 0.21f);
        public List<Light> lamps = new List<Light>();
        public List<float> lampBase = new List<float>();

        bool nightSkyOn;
        bool adhanDone;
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
                // main.gd 565-569: the call to prayer when the day passes 0.74, re-armed before 0.5
                if (!adhanDone && before < 0.74f && tod >= 0.74f)
                {
                    adhanDone = true;
                    Sfx.Adhan();
                    var gr = FindFirstObjectByType<GameRoot>();
                    if (gr != null) gr.Toast("الأذان — المغرب");
                }
                else if (tod < 0.5f) adhanDone = false;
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
                float sx = -Mathf.Lerp(6f, 66f, Mathf.Clamp(elev, 0f, 1f));
                float sy = -28f - 55f * (tod - 0.5f) + sunAzimuth;
                var gq = Quaternion.Euler(0f, sy, 0f) * Quaternion.Euler(sx, 0f, 0f);
                Vector3 gdir = gq * new Vector3(0f, 0f, -1f);
                sun.transform.rotation = Quaternion.LookRotation(new Vector3(gdir.x, gdir.y, -gdir.z));
                var cDay = new Color(1f, 0.92f, 0.78f);
                var cDusk = new Color(1f, 0.55f, 0.26f);
                var cNight = new Color(0.55f, 0.66f, 0.92f);
                sun.color = Color.Lerp(Color.Lerp(cDay, cDusk, dusk), cNight, night);
                sun.intensity = Mathf.Lerp(0.26f, 0.88f, day) * sunGain;
            }

            RenderSettings.ambientIntensity = Mathf.Lerp(0.50f, 0.66f, day) * ambientGain;
            if (trilight)
            {
                float ai = RenderSettings.ambientIntensity;
                float nm = Mathf.Lerp(1f, 0.30f, night);
                var nt = Color.Lerp(Color.white, new Color(0.55f, 0.68f, 1f), night);
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = ambSky * (ai * nm) * nt;
                RenderSettings.ambientEquatorColor = ambEq * (ai * nm) * nt;
                RenderSettings.ambientGroundColor = ambGround * (ai * nm) * nt;
            }
            RenderSettings.fogColor = Color.Lerp(
                Color.Lerp(new Color(0.88f, 0.8f, 0.66f), new Color(0.9f, 0.5f, 0.3f), dusk),
                new Color(0.09f, 0.11f, 0.17f), night);
            RenderSettings.fogDensity = Mathf.Lerp(0.0016f, 0.0032f, night);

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

            for (int i = 0; i < lamps.Count && i < lampBase.Count; i++)
            {
                if (lamps[i] == null) continue;
                lamps[i].intensity = Mathf.Lerp(0f, lampBase[i], Mathf.Clamp01(1f - day * 1.6f));
            }
        }
    }
}
