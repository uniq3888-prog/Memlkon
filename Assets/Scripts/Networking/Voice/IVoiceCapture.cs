using System;
using Fusion;
using Photon.Voice.Unity;

namespace MimesisClone.Networking.Voice
{
    /// <summary>
    /// Interface for the voice capture service that records player speech on the host.
    /// </summary>
    public interface IVoiceCapture
    {
        /// <summary>
        /// Begin capturing audio from a player's Speaker component.
        /// Called when a player joins and their Speaker is linked.
        /// </summary>
        void BeginCapture(PlayerRef player, Speaker speaker);

        /// <summary>
        /// Stop capturing audio from a player.
        /// Called when a player leaves the session.
        /// </summary>
        void StopCapture(PlayerRef player);

        /// <summary>
        /// Fired when a complete phrase has been segmented from a player's audio stream.
        /// </summary>
        event Action<VoicePhrase> OnPhraseRecorded;
    }
}
