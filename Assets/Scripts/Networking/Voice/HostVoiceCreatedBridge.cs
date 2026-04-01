using Photon.Voice;
using Photon.Voice.Unity;
using UnityEngine;

namespace MimesisClone.Networking.Voice
{
    /// <summary>
    /// Bridge component attached to the same GameObject as the Recorder.
    /// Catches the PhotonVoiceCreated Unity message and forwards it to
    /// HostVoiceCaptureService so the local voice processor can be attached.
    /// </summary>
    public class HostVoiceCreatedBridge : MonoBehaviour
    {
        private HostVoiceCaptureService _captureService;

        public void Configure(HostVoiceCaptureService captureService)
        {
            _captureService = captureService;
        }

        /// <summary>
        /// Unity message called by Photon Voice when a local voice is created.
        /// This fires on the same GameObject as the Recorder.
        /// </summary>
        private void PhotonVoiceCreated(PhotonVoiceCreatedParams voiceParams)
        {
            Debug.Log($"[VoiceCapture] PhotonVoiceCreated fired (voice={voiceParams.Voice?.GetType().Name})");
            _captureService?.OnHostVoiceCreated(voiceParams.Voice);
        }
    }
}
