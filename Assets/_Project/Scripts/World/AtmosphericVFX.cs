using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace TomorrowsCrime.World
{
    /// <summary>
    /// Spawns cinematic atmospheric visual effects: subtle warm-brass ambient dust motes,
    /// ensures the global URP Post-Processing Volume has a valid profile in both Editor and builds,
    /// enables post-processing on gameplay/cinematic cameras, and configures Trilight gradient ambient.
    /// </summary>
    public static class AtmosphericVFX
    {
        private static Material _cachedMoteMaterial;
        private static Material _cachedFireplaceParticleMat;

        public static GameObject CreateDustMotes(Transform parent, Vector3 position, Vector3 volumeSize)
        {
            var go = new GameObject("Atmospheric_DustMotes");
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = position;

            // Subtle, palette-tinted interior dust motes (craft-game-floors vfx recipe)
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6.0f, 10.0f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.03f, 0.09f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.018f, 0.042f);
            main.maxParticles = 24;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.96f, 0.85f, 0.52f, 0.22f),
                new Color(0.83f, 0.72f, 0.42f, 0.10f));

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 2.8f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(
                Mathf.Max(2f, volumeSize.x),
                Mathf.Max(1.5f, volumeSize.y),
                Mathf.Max(2f, volumeSize.z));

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.04f, 0.04f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.03f, 0.02f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.04f, 0.04f);

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            var sizeCurve = new AnimationCurve(
                new Keyframe(0f, 0f),
                new Keyframe(0.2f, 1f),
                new Keyframe(0.8f, 1f),
                new Keyframe(1f, 0f));
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

            var psr = go.GetComponent<ParticleSystemRenderer>();
            if (psr != null)
            {
                if (_cachedMoteMaterial == null)
                {
                    Shader s = Shader.Find("Sprites/Default");
                    if (s != null)
                    {
                        _cachedMoteMaterial = new Material(s) { name = "M_AmbientDustMote" };
                    }
                }
                if (_cachedMoteMaterial != null) psr.sharedMaterial = _cachedMoteMaterial;
                psr.shadowCastingMode = ShadowCastingMode.Off;
                psr.receiveShadows = false;
            }

            return go;
        }

        public static void EnsureCameraPostProcessing(Camera cam)
        {
            if (cam == null) return;
            var ucd = cam.GetComponent<UniversalAdditionalCameraData>();
            if (ucd == null) ucd = cam.gameObject.AddComponent<UniversalAdditionalCameraData>();
            ucd.renderPostProcessing = true;
            ucd.volumeLayerMask |= (1 << 0);
        }

        public static void ApplyMeridianAmbientLighting()
        {
            // Eliminate Unity's default procedural daylight skybox globally so no mirror or brass
            // surface anywhere inside the 1928 interior hotel ever reflects a blue sky & grey horizon.
            RenderSettings.skybox = null;
            RenderSettings.reflectionIntensity = 0.78f;

            // Rich Linear-calibrated Trilight gradient ambient per Meridian House palette
            // (keeps shadows alive with cool peacock bounce & warm walnut floor bounce)
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.26f, 0.34f, 0.46f).linear * 0.85f;     // Midnight peacock navy fill
            RenderSettings.ambientEquatorColor = new Color(0.34f, 0.33f, 0.34f).linear * 0.85f; // Crisp legible interior bounce
            RenderSettings.ambientGroundColor = new Color(0.22f, 0.16f, 0.12f).linear * 0.85f;  // Warm walnut bounce
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.08f, 0.10f, 0.14f);
            RenderSettings.fogDensity = 0.0045f;
        }

        public static GameObject CreateFireplaceEmbersAndSmoke(Transform parent, Vector3 localPos)
        {
            var root = new GameObject("Fireplace_AtmosphericParticles");
            if (parent != null) root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;

            if (_cachedFireplaceParticleMat == null)
            {
                Shader spriteShader = Shader.Find("Sprites/Default");
                if (spriteShader != null) _cachedFireplaceParticleMat = new Material(spriteShader) { name = "M_FireplaceParticle" };
            }
            Material sharedMat = _cachedFireplaceParticleMat;

            // 1. Warm Rising Ember Sparks
            var emberGo = new GameObject("Fireplace_Embers_PS");
            emberGo.transform.SetParent(root.transform, false);
            var emberPs = emberGo.AddComponent<ParticleSystem>();
            var em = emberPs.main;
            em.loop = true;
            em.playOnAwake = true;
            em.simulationSpace = ParticleSystemSimulationSpace.World;
            em.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 2.2f);
            em.startSpeed = new ParticleSystem.MinMaxCurve(0.22f, 0.55f);
            em.startSize = new ParticleSystem.MinMaxCurve(0.014f, 0.030f);
            em.maxParticles = 18;
            em.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.0f, 0.58f, 0.14f, 0.92f),
                new Color(1.0f, 0.30f, 0.05f, 0.78f));

            var emEmission = emberPs.emission;
            emEmission.rateOverTime = 7.5f;

            var emShape = emberPs.shape;
            emShape.shapeType = ParticleSystemShapeType.Box;
            emShape.scale = new Vector3(0.86f, 0.08f, 0.24f);

            var emVel = emberPs.velocityOverLifetime;
            emVel.enabled = true;
            emVel.space = ParticleSystemSimulationSpace.World;
            emVel.x = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);
            emVel.y = new ParticleSystem.MinMaxCurve(0.18f, 0.42f);
            emVel.z = new ParticleSystem.MinMaxCurve(-0.06f, 0.06f);

            var emSize = emberPs.sizeOverLifetime;
            emSize.enabled = true;
            emSize.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.8f),
                new Keyframe(0.5f, 1.0f),
                new Keyframe(1f, 0.0f)));

            var emPsr = emberGo.GetComponent<ParticleSystemRenderer>();
            if (emPsr != null)
            {
                if (sharedMat != null) emPsr.sharedMaterial = sharedMat;
                emPsr.shadowCastingMode = ShadowCastingMode.Off;
                emPsr.receiveShadows = false;
            }

            // 2. Subtle Warm Translucent Hearth Smoke Wisps
            var smokeGo = new GameObject("Fireplace_Smoke_PS");
            smokeGo.transform.SetParent(root.transform, false);
            smokeGo.transform.localPosition = new Vector3(0f, 0.26f, -0.02f);
            var smokePs = smokeGo.AddComponent<ParticleSystem>();
            var sm = smokePs.main;
            sm.loop = true;
            sm.playOnAwake = true;
            sm.simulationSpace = ParticleSystemSimulationSpace.World;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 2.8f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(0.14f, 0.26f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.24f);
            sm.maxParticles = 12;
            sm.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.28f, 0.24f, 0.22f, 0.14f),
                new Color(0.16f, 0.14f, 0.13f, 0.07f));

            var smEmission = smokePs.emission;
            smEmission.rateOverTime = 3.2f;

            var smShape = smokePs.shape;
            smShape.shapeType = ParticleSystemShapeType.Box;
            smShape.scale = new Vector3(0.68f, 0.06f, 0.18f);

            var smVel = smokePs.velocityOverLifetime;
            smVel.enabled = true;
            smVel.space = ParticleSystemSimulationSpace.World;
            smVel.x = new ParticleSystem.MinMaxCurve(-0.04f, 0.04f);
            smVel.y = new ParticleSystem.MinMaxCurve(0.22f, 0.36f);
            smVel.z = new ParticleSystem.MinMaxCurve(-0.04f, 0.04f);

            var smPsr = smokeGo.GetComponent<ParticleSystemRenderer>();
            if (smPsr != null)
            {
                if (sharedMat != null) smPsr.sharedMaterial = sharedMat;
                smPsr.shadowCastingMode = ShadowCastingMode.Off;
                smPsr.receiveShadows = false;
            }

            return root;
        }

        public static Volume EnsureGlobalPostProcessingVolume(Transform parent)
        {
            ApplyMeridianAmbientLighting();

            Volume vol = null;
            var allVols = Object.FindObjectsByType<Volume>();
            foreach (var v in allVols)
            {
                if (v != null && v.isGlobal)
                {
                    vol = v;
                    break;
                }
            }

            if (vol == null)
            {
                var volGo = new GameObject("[PostProcessing_GlobalVolume]");
                if (parent != null) volGo.transform.SetParent(parent);
                vol = volGo.AddComponent<Volume>();
                vol.isGlobal = true;
                vol.priority = 1f;
                vol.weight = 1.0f;
            }

            if (vol.sharedProfile == null)
            {
#if UNITY_EDITOR
                var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/_Project/Settings/Cinematic_VolumeProfile.asset");
                if (profile != null)
                {
                    vol.sharedProfile = profile;
                }
#endif
                if (vol.sharedProfile == null)
                {
                    vol.sharedProfile = CreateRuntimeFallbackProfile();
                }
            }

            EnsureCameraPostProcessing(Camera.main);
            return vol;
        }

        private static VolumeProfile CreateRuntimeFallbackProfile()
        {
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "MeridianHouse_RuntimeProfile";

            var tm = profile.Add<Tonemapping>(true);
            tm.mode.Override(TonemappingMode.ACES);

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.28f);
            bloom.intensity.Override(0.24f);
            bloom.scatter.Override(0.58f);
            bloom.tint.Override(new Color(1.0f, 0.90f, 0.72f));

            var vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.20f);
            vig.smoothness.Override(0.42f);
            vig.color.Override(new Color(0.02f, 0.03f, 0.06f));

            var ca = profile.Add<ColorAdjustments>(true);
            ca.contrast.Override(12f);
            ca.saturation.Override(8f);
            ca.postExposure.Override(0.16f);

            var wb = profile.Add<WhiteBalance>(true);
            wb.temperature.Override(8f);
            wb.tint.Override(1.0f);

            var grain = profile.Add<FilmGrain>(true);
            grain.type.Override(FilmGrainLookup.Thin1);
            grain.intensity.Override(0.06f);

            return profile;
        }
    }
}
