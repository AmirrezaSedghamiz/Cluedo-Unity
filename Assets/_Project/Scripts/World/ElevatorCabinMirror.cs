using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace TomorrowsCrime.World
{
    /// <summary>
    /// Renders a lightweight, warm antique smoked-glass live planar reflection onto the elevator cabin's
    /// East vanity mirror so it reflects the mahogany cabin interior, brass sconces, and player —
    /// never a skybox or blank horizon.
    /// Allocates RenderTextures lazily only in Play Mode and disposes them cleanly on destroy.
    /// </summary>
    public class ElevatorCabinMirror : MonoBehaviour
    {
        [Header("Mirror Plane (Cabin Local Space)")]
        [SerializeField] private Vector3 mirrorLocalPos = new Vector3(1.046f, 1.58f, 0f);
        [SerializeField] private Vector2 mirrorSize = new Vector2(1.04f, 1.10f);
        [SerializeField] private int renderTextureResolution = 256;
        [SerializeField] private float maxRenderDistance = 4.5f;
        [SerializeField] private float updateInterval = 0.10f;
        [SerializeField] private Color antiqueTint = new Color(0.88f, 0.84f, 0.78f, 1f);

        private RenderTexture _mirrorRT;
        private Camera _mirrorCam;
        private Camera _mainCam;
        private Renderer _liveQuadRenderer;
        private Material _mirrorMat;
        private float _updateTimer;
        private bool _initialized;

        private void Start()
        {
            if (Application.isPlaying)
            {
                EnsureInitialized();
            }
        }

        private void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;

            _mirrorRT = new RenderTexture(renderTextureResolution, renderTextureResolution, 16, RenderTextureFormat.Default)
            {
                name = "RT_ElevatorCabinMirror",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                useMipMap = false,
                autoGenerateMips = false
            };
            _mirrorRT.Create();

            // Mirror camera sits just in front of East wall facing West (-X) into cabin
            var camGo = new GameObject("Cabin_Mirror_CaptureCam");
            camGo.transform.SetParent(transform, false);
            camGo.transform.localPosition = new Vector3(mirrorLocalPos.x - 0.006f, mirrorLocalPos.y, mirrorLocalPos.z);
            camGo.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);

            _mirrorCam = camGo.AddComponent<Camera>();
            _mirrorCam.targetTexture = _mirrorRT;
            _mirrorCam.clearFlags = CameraClearFlags.SolidColor;
            _mirrorCam.backgroundColor = new Color(0.08f, 0.06f, 0.05f, 1f);
            _mirrorCam.fieldOfView = 62f;
            _mirrorCam.aspect = mirrorSize.x / Mathf.Max(0.01f, mirrorSize.y);
            _mirrorCam.nearClipPlane = 0.08f;
            _mirrorCam.farClipPlane = 8f;
            _mirrorCam.cullingMask = ~0;
            _mirrorCam.allowHDR = false;
            _mirrorCam.enabled = false; // Manually driven when player is nearby
            var mirrorUcd = camGo.GetComponent<UniversalAdditionalCameraData>() ?? camGo.AddComponent<UniversalAdditionalCameraData>();
            mirrorUcd.renderPostProcessing = false;

            // Flush quad displaying live horizontally-mirrored reflection inside brass frame
            var quadGo = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quadGo.name = "Cabin_Mirror_LiveSurface";
            quadGo.transform.SetParent(transform, false);
            quadGo.transform.localPosition = mirrorLocalPos;
            // Unity Quad front normal (-Z) rotated +90 deg around Y faces West (-X) into cabin
            quadGo.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            quadGo.transform.localScale = new Vector3(mirrorSize.x, mirrorSize.y, 1f);

            var col = quadGo.GetComponent<Collider>();
            if (col != null) Destroy(col);

            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture");
            _mirrorMat = new Material(unlitShader) { name = "M_ElevatorCabinMirror_Live" };
            if (_mirrorMat.HasProperty("_BaseMap"))
            {
                _mirrorMat.SetTexture("_BaseMap", _mirrorRT);
                _mirrorMat.SetTextureScale("_BaseMap", new Vector2(-1f, 1f));
                _mirrorMat.SetTextureOffset("_BaseMap", new Vector2(1f, 0f));
            }
            if (_mirrorMat.HasProperty("_MainTex"))
            {
                _mirrorMat.SetTexture("_MainTex", _mirrorRT);
                _mirrorMat.SetTextureScale("_MainTex", new Vector2(-1f, 1f));
                _mirrorMat.SetTextureOffset("_MainTex", new Vector2(1f, 0f));
            }
            if (_mirrorMat.HasProperty("_BaseColor")) _mirrorMat.SetColor("_BaseColor", antiqueTint);
            if (_mirrorMat.HasProperty("_Color")) _mirrorMat.SetColor("_Color", antiqueTint);

            _liveQuadRenderer = quadGo.GetComponent<Renderer>();
            if (_liveQuadRenderer != null)
            {
                _liveQuadRenderer.sharedMaterial = _mirrorMat;
                _liveQuadRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _liveQuadRenderer.receiveShadows = false;
            }

            // Render once immediately when world rendering is active so mirror is never blank on frame 1
            if (!TomorrowsCrime.UI.Core.UIManager.IsWorldRenderingSuppressed)
            {
                RenderMirrorNow();
            }
        }

        private void LateUpdate()
        {
            if (!Application.isPlaying || !_initialized || _mirrorCam == null || _liveQuadRenderer == null) return;
            if (TomorrowsCrime.UI.Core.UIManager.IsWorldRenderingSuppressed ||
                TomorrowsCrime.UI.Intro.StoryIntroVideoController.IsPlayingIntro) return;

            if (_mainCam == null) _mainCam = Camera.main;
            Camera mainCam = _mainCam;
            if (mainCam == null) return;

            if (Mathf.Abs(mainCam.transform.position.y - transform.position.y) > 2.8f) return;
            float sqrDist = (mainCam.transform.position - transform.position).sqrMagnitude;
            if (sqrDist > maxRenderDistance * maxRenderDistance) return;

            _updateTimer += Time.unscaledDeltaTime;
            if (_updateTimer < updateInterval) return;
            _updateTimer = 0f;

            RenderMirrorNow();
        }

        private void RenderMirrorNow()
        {
            if (_mirrorCam == null || _liveQuadRenderer == null) return;
            _liveQuadRenderer.enabled = false;
            _mirrorCam.Render();
            _liveQuadRenderer.enabled = true;
        }

        private void OnDestroy()
        {
            if (_mirrorCam != null) _mirrorCam.targetTexture = null;
            if (_mirrorRT != null)
            {
                _mirrorRT.Release();
                Destroy(_mirrorRT);
                _mirrorRT = null;
            }
            if (_mirrorMat != null)
            {
                Destroy(_mirrorMat);
                _mirrorMat = null;
            }
        }
    }
}
