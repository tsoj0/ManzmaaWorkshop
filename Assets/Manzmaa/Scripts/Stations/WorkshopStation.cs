using System;
using TMPro;
using UnityEngine;
using UnityEngine.Video;

/// <summary>
/// The workshop station board. It follows PhaseManager's current phase (no change to the phase code):
/// for each stage it shows the stage title, puts that stage's tutorial video on the screen and holds
/// that stage's tools (StationTool) for the player to pick up.
///
/// Video: one VideoPlayer renders into one RenderTexture shown on the Screen quad, looping, with sound
/// from the board's AudioSource. It only plays while the player is within playDistance (Quest cost).
/// A stage without a clip shows its poster, or a flat placeholder colour with "video coming soon".
/// </summary>
public class WorkshopStation : MonoBehaviour
{
    [Serializable]
    public class Stage
    {
        public string id;
        public PhaseManager.Phase phase;
        public string titleMN;
        public string titleEN;
        [Tooltip("Tutorial video for this stage (H.264 MP4, 1280x720). Empty = placeholder.")]
        public VideoClip video;
        [Tooltip("Still shown when the video isn't playing. Empty = placeholder colour.")]
        public Texture2D poster;
        public Color placeholderColor = Color.gray;
        [Tooltip("The tools this stage gives the player (they wait on the station).")]
        public StationTool[] tools;
    }

    [SerializeField] private Stage[] stages = Array.Empty<Stage>();

    [Header("Board parts")]
    [SerializeField] private Renderer screen;
    [SerializeField] private VideoPlayer videoPlayer;
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private TMP_Text titleMN;
    [SerializeField] private TMP_Text titleEN;
    [SerializeField] private TMP_Text stepNumber;
    [SerializeField] private TMP_Text screenLabel;

    [Header("Playback")]
    [Tooltip("The video plays only while the player's head is this close (meters).")]
    [SerializeField] private float playDistance = 7f;
    [SerializeField, Range(0f, 1f)] private float posterBrightness = 1f;

    public int CurrentIndex { get; private set; } = -1;
    public Stage Current => CurrentIndex >= 0 && CurrentIndex < stages.Length ? stages[CurrentIndex] : null;

    private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    private RenderTexture _rt;
    private MaterialPropertyBlock _block;
    private Transform _head;
    private bool _showingVideo;

    private void Awake()
    {
        _block = new MaterialPropertyBlock();
        _rt = new RenderTexture(1280, 720, 0) { name = "StationVideoRT", useMipMap = false };

        if (videoPlayer != null)
        {
            videoPlayer.playOnAwake = false;
            videoPlayer.isLooping = true;
            videoPlayer.renderMode = VideoRenderMode.RenderTexture;
            videoPlayer.targetTexture = _rt;
            if (audioSource != null)
            {
                videoPlayer.audioOutputMode = VideoAudioOutputMode.AudioSource;
                videoPlayer.SetTargetAudioSource(0, audioSource);
            }
        }
    }

    private void Start()
    {
        var rig = FindAnyObjectByType<OVRCameraRig>();
        _head = rig != null ? rig.centerEyeAnchor : (Camera.main != null ? Camera.main.transform : null);
    }

    private void OnDestroy()
    {
        if (_rt != null) _rt.Release();
    }

    private void Update()
    {
        var phase = PhaseManager.Instance != null ? PhaseManager.Instance.Current : PhaseManager.Phase.Shearing;
        int index = Array.FindIndex(stages, s => s.phase == phase);
        if (index != CurrentIndex) ShowStage(index);

        var stage = Current;
        bool canPlay = stage != null && stage.video != null && videoPlayer != null;
        bool near = _head == null || Vector3.Distance(_head.position, transform.position) <= playDistance;

        if (canPlay && near && !videoPlayer.isPlaying)
        {
            videoPlayer.Play();
            SetScreen(_rt, 1f);
            _showingVideo = true;
        }
        else if (_showingVideo && (!canPlay || !near))
        {
            if (videoPlayer != null) videoPlayer.Pause();
            ShowPoster(stage);
            _showingVideo = false;
        }
    }

    /// <summary>Switch the board to a stage (title, screen, video). Logged as [Station] id: shown.</summary>
    public void ShowStage(int index)
    {
        if (videoPlayer != null) videoPlayer.Stop();
        _showingVideo = false;
        CurrentIndex = index;
        var stage = Current;

        if (titleMN != null) titleMN.text = stage?.titleMN ?? "";
        if (titleEN != null) titleEN.text = stage?.titleEN ?? "";
        if (stepNumber != null) stepNumber.text = stage != null ? (index + 1).ToString() : "";
        if (videoPlayer != null) videoPlayer.clip = stage?.video;

        ShowPoster(stage);
        if (stage != null) Debug.Log($"[Station] {stage.id}: shown ({(stage.video != null ? stage.video.name : "video placeholder")})");
    }

    private void ShowPoster(Stage stage)
    {
        if (stage != null && stage.poster != null) SetScreen(stage.poster, posterBrightness);
        else SetScreen(Texture2D.whiteTexture, posterBrightness, stage != null ? stage.placeholderColor : Color.black);

        if (screenLabel != null)
        {
            bool placeholder = stage != null && stage.video == null;
            screenLabel.gameObject.SetActive(placeholder);
            if (placeholder) screenLabel.text = $"{stage.titleEN}\n<size=60%>tutorial video coming soon</size>";
        }
    }

    private void SetScreen(Texture tex, float brightness, Color? tint = null)
    {
        if (screen == null) return;
        if (screenLabel != null && tex == _rt) screenLabel.gameObject.SetActive(false);
        if (_block == null) _block = new MaterialPropertyBlock();   // also used from the editor builder
        screen.GetPropertyBlock(_block);
        _block.SetTexture(BaseMapId, tex);
        Color c = (tint ?? Color.white) * brightness;
        c.a = 1f;
        _block.SetColor(BaseColorId, c);
        screen.SetPropertyBlock(_block);
    }
}
