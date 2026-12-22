using Definitions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace UI.Guides
{
    public class GuideSlot : MonoBehaviour
    {
        [SerializeField] private TMP_Text guideName;
        [SerializeField] private TMP_Text guideDescription;
        [SerializeField] private VideoPlayer videoPlayer;
        [SerializeField] private RectTransform videoRect;
        [SerializeField] private RawImage rawImage;
        [SerializeField] private Button playButton;
        [SerializeField] private GameObject plug;

        private GuidesPanel _guidesPanel;
        private GuideInfo _guideInfo; 
        private bool _playing;

        private void Awake()
        {
            videoPlayer.playOnAwake = false;
            videoPlayer.prepareCompleted += OnPrepared;
            videoPlayer.seekCompleted += OnSeekCompleted;
            playButton.onClick.AddListener(Play);
        }

        private void OnEnable()
        {
            ShowPreview();
        }

        private void OnDestroy()
        {
            videoPlayer.prepareCompleted -= OnPrepared;
            videoPlayer.seekCompleted -= OnSeekCompleted;
        }

        private void OnPrepared(VideoPlayer vp)
        {
            if (!isActiveAndEnabled || _playing) return;
            vp.Play();
            vp.Pause();
        }

        private void ShowPreview()
        {
            if (_guideInfo == null || _playing) return;
            plug.SetActive(true);
            if (videoPlayer.isPrepared) OnPrepared(videoPlayer);
            else videoPlayer.Prepare();
        }

        public void Play()
        {
            if (!isActiveAndEnabled) return;
            _guidesPanel.StopAll();
            _playing = true;
            videoPlayer.Play();
            plug.SetActive(false);
        }

        public void Stop()
        {
            _playing = false;
            plug.SetActive(true);
            if (!isActiveAndEnabled) return;
            if (!videoPlayer.isPrepared) return;
            videoPlayer.Pause();
            videoPlayer.frame = 0;
        }

        private void OnSeekCompleted(VideoPlayer vp)
        {
            if (!isActiveAndEnabled || _playing) return;
            vp.Play();
            vp.Pause();
        }

        public void Init(GuideInfo guideInfo, GuidesPanel guidesPanel)
        {
            _guidesPanel = guidesPanel;
            _guideInfo = guideInfo;
            videoRect.sizeDelta = guideInfo.size;
            guideName.text = guideInfo.guideName;
            guideDescription.text = guideInfo.description;

            videoPlayer.clip = guideInfo.clip;
            videoPlayer.targetTexture = guideInfo.texture;
            rawImage.texture = guideInfo.texture;
            ShowPreview();
        }
    }
}