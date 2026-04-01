using System;
using System.Collections.Generic;
using Fusion;
using Fusion.Sockets;
using UnityEngine;

namespace MimesisClone.Networking.Voice
{
    /// <summary>
    /// Distributes recorded voice phrases from the host to all clients using
    /// Fusion's reliable data streaming API. On receive, phrases are added to
    /// the local <see cref="VoicePhraseLibrary"/>.
    /// </summary>
    public class VoicePhraseSync : MonoBehaviour
    {
        // Top 4 bytes of the reliable-data key used to identify voice-phrase packets.
        private const int VoicePhraseKeyPrefix = 0x564F4943; // "VOIC" in ASCII
        private const int MessageTypeUpload = 1;
        private const int MessageTypeCanonical = 2;

        private VoicePhraseLibrary _library;
        private NetworkRunner _runner;
        private IVoiceCapture _captureService;
        private int _nextCanonicalPhraseId = 1;

        /// <summary>
        /// Inject required dependencies. Call once during setup.
        /// </summary>
        public void Configure(VoicePhraseLibrary library, NetworkRunner runner, IVoiceCapture captureService)
        {
            _library = library ?? throw new ArgumentNullException(nameof(library));
            _runner = runner ?? throw new ArgumentNullException(nameof(runner));

            if (_captureService != null)
                _captureService.OnPhraseRecorded -= HandlePhraseRecorded;

            _captureService = captureService;

            if (_captureService != null)
                _captureService.OnPhraseRecorded += HandlePhraseRecorded;
        }

        private void OnDestroy()
        {
            if (_captureService != null)
                _captureService.OnPhraseRecorded -= HandlePhraseRecorded;
        }

        // ── Host side: serialize & send ─────────────────────────────────────

        private void HandlePhraseRecorded(VoicePhrase phrase)
        {
            if (_runner == null || phrase == null)
                return;

            if (_runner.IsServer)
            {
                var canonicalPhrase = CreateCanonicalPhrase(phrase);
                var canonicalPayload = SerializeCanonical(canonicalPhrase);
                _library.AddPhrase(canonicalPhrase);
                BroadcastCanonicalPhraseToPlayers(canonicalPhrase, canonicalPayload);
                Debug.Log($"[VoicePhraseSync] Broadcast host phrase id={canonicalPhrase.PhraseId}, " +
                          $"player={canonicalPhrase.SourcePlayerId}, size={canonicalPayload.Length}B, " +
                          $"duration={canonicalPhrase.DurationSeconds:F2}s");
                return;
            }

            var uploadPayload = SerializeUpload(phrase);
            var key = ReliableKey.FromInts(VoicePhraseKeyPrefix, MessageTypeUpload, phrase.PhraseId, phrase.SourcePlayerId);
            _runner.SendReliableDataToServer(key, uploadPayload);
            Debug.Log($"[VoicePhraseSync] Uploaded local phrase tempId={phrase.PhraseId}, " +
                      $"player={phrase.SourcePlayerId}, size={uploadPayload.Length}B, " +
                      $"duration={phrase.DurationSeconds:F2}s");
        }

        // ── Client side: deserialize & store ────────────────────────────────

        /// <summary>
        /// Sends all existing phrases in the library to a newly joined player.
        /// Called from FusionSession.OnPlayerJoined to support late-join.
        /// </summary>
        public void SendExistingPhrasesToPlayer(PlayerRef player)
        {
            if (_runner == null || !_runner.IsServer || _library == null)
                return;

            var allPhrases = _library.GetAllPhrases();
            if (allPhrases.Count == 0)
                return;

            foreach (var phrase in allPhrases)
            {
                byte[] payload = SerializeCanonical(phrase);
                var key = ReliableKey.FromInts(VoicePhraseKeyPrefix, MessageTypeCanonical, phrase.PhraseId, phrase.SourcePlayerId);
                _runner.SendReliableDataToPlayer(player, key, payload);
            }

            Debug.Log($"[VoicePhraseSync] Sent {allPhrases.Count} existing phrases to late-join player {player}");
        }

        /// <summary>
        /// Called by <see cref="FusionSession.OnReliableDataReceived"/> to
        /// deliver incoming phrase data on clients.
        /// </summary>
        public void HandleReliableDataReceived(PlayerRef sender, ReliableKey key, ArraySegment<byte> data)
        {
            // Check prefix to make sure this packet is ours
            key.GetInts(out int k0, out int messageType, out _, out _);
            if (k0 != VoicePhraseKeyPrefix)
                return;

            byte[] bytes = new byte[data.Count];
            Array.Copy(data.Array!, data.Offset, bytes, 0, data.Count);

            if (_runner != null && _runner.IsServer)
            {
                if (messageType != MessageTypeUpload)
                    return;

                var uploadedPhrase = DeserializeUpload(bytes);
                if (uploadedPhrase == null)
                {
                    Debug.LogWarning("[VoicePhraseSync] Failed to deserialize uploaded client phrase.");
                    return;
                }

                var canonicalPhrase = CreateCanonicalPhrase(uploadedPhrase);
                var canonicalPayload = SerializeCanonical(canonicalPhrase);
                _library.AddPhrase(canonicalPhrase);
                BroadcastCanonicalPhraseToPlayers(canonicalPhrase, canonicalPayload);
                Debug.Log($"[VoicePhraseSync] Received client phrase tempId={uploadedPhrase.PhraseId}, canonicalId={canonicalPhrase.PhraseId}, " +
                          $"player={canonicalPhrase.SourcePlayerId}, duration={canonicalPhrase.DurationSeconds:F2}s; rebroadcasted");
                return;
            }

            if (messageType != MessageTypeCanonical)
                return;

            var phrase = DeserializeCanonical(bytes);
            if (phrase == null)
            {
                Debug.LogWarning("[VoicePhraseSync] Failed to deserialize canonical phrase.");
                return;
            }

            _library.AddPhrase(phrase);
            Debug.Log($"[VoicePhraseSync] Received canonical phrase id={phrase.PhraseId}, " +
                      $"player={phrase.SourcePlayerId}, duration={phrase.DurationSeconds:F2}s");
        }

        private void BroadcastCanonicalPhraseToPlayers(VoicePhrase phrase, byte[] payload)
        {
            if (_runner == null || !_runner.IsServer || phrase == null || payload == null)
                return;

            var key = ReliableKey.FromInts(VoicePhraseKeyPrefix, MessageTypeCanonical, phrase.PhraseId, phrase.SourcePlayerId);
            foreach (var playerRef in _runner.ActivePlayers)
            {
                if (playerRef == _runner.LocalPlayer)
                    continue;

                _runner.SendReliableDataToPlayer(playerRef, key, payload);
            }
        }

        private VoicePhrase CreateCanonicalPhrase(VoicePhrase phrase)
        {
            var canonicalId = _nextCanonicalPhraseId++;
            var canonicalRecordedAt = _runner != null ? _runner.SimulationTime : Time.timeAsDouble;
            return new VoicePhrase(
                canonicalId,
                phrase.SourcePlayerId,
                phrase.PcmData,
                phrase.SampleRate,
                phrase.Channels,
                phrase.Context,
                canonicalRecordedAt);
        }

        // ── Serialization ───────────────────────────────────────────────────
        //
        // Packet layout:
        //   [4B phraseId] [4B sourcePlayerId] [4B sampleRate] [4B channels]
        //   [12B position (3 floats)] [12B lookDir (3 floats)]
        //   [4B actionState (int)] [4B heldItemId] [1B isNearOther] [1B isLookingAtOther]
        //   [4B pcmSampleCount] [pcmSampleCount * 2 bytes as Int16]
        //
        // PCM is stored as Int16 for ~50 % compression vs float32.
        // ────────────────────────────────────────────────────────────────────

        private static byte[] SerializeCanonical(VoicePhrase phrase)
        {
            int pcmCount = phrase.PcmData.Length;
            // Header: 4+4+4+4 + 12+12 + 4+4+1+1 + 4 = 54 bytes
            int headerSize = 54;
            int trailerSize = 8;
            int pcmBytes = pcmCount * 2; // Int16 per sample
            byte[] buf = new byte[headerSize + pcmBytes + trailerSize];
            int offset = 0;

            WriteInt(buf, ref offset, phrase.PhraseId);
            WriteInt(buf, ref offset, phrase.SourcePlayerId);
            WriteInt(buf, ref offset, phrase.SampleRate);
            WriteInt(buf, ref offset, phrase.Channels);

            WriteVector3(buf, ref offset, phrase.Context.Position);
            WriteVector3(buf, ref offset, phrase.Context.LookDirection);
            WriteInt(buf, ref offset, (int)phrase.Context.ActionState);
            WriteInt(buf, ref offset, phrase.Context.HeldItemId);
            buf[offset++] = phrase.Context.IsNearOtherPlayer ? (byte)1 : (byte)0;
            buf[offset++] = phrase.Context.IsLookingAtOtherPlayer ? (byte)1 : (byte)0;

            WriteInt(buf, ref offset, pcmCount);

            for (int i = 0; i < pcmCount; i++)
            {
                short s = (short)Mathf.Clamp(phrase.PcmData[i] * 32767f, short.MinValue, short.MaxValue);
                buf[offset++] = (byte)(s & 0xFF);
                buf[offset++] = (byte)((s >> 8) & 0xFF);
            }

            WriteDouble(buf, ref offset, phrase.RecordedAtTime);

            return buf;
        }

        private static byte[] SerializeUpload(VoicePhrase phrase)
        {
            return SerializeCanonical(phrase);
        }

        private static VoicePhrase DeserializeCanonical(byte[] buf)
        {
            if (buf == null || buf.Length < 53)
                return null;

            int offset = 0;

            int phraseId = ReadInt(buf, ref offset);
            int sourcePlayerId = ReadInt(buf, ref offset);
            int sampleRate = ReadInt(buf, ref offset);
            int channels = ReadInt(buf, ref offset);

            Vector3 position = ReadVector3(buf, ref offset);
            Vector3 lookDir = ReadVector3(buf, ref offset);
            var actionState = (PlayerActionState)ReadInt(buf, ref offset);
            int heldItemId = ReadInt(buf, ref offset);
            bool isNear = buf[offset++] != 0;

            bool isLookingAtOther = false;
            int pcmCount = 0;

            // Backward compatibility:
            // old packets:  [isNear][pcmCount]
            // new packets:  [isNear][isLookingAtOther][pcmCount]
            var oldPcmOffset = offset;
            var newPcmOffset = offset + 1;
            var canReadOld = oldPcmOffset + 4 <= buf.Length;
            var canReadNew = newPcmOffset + 4 <= buf.Length;
            var parsedAsNew = false;

            if (canReadNew)
            {
                var pcmCountNew = ReadIntAt(buf, newPcmOffset);
                var expectedNewLength = newPcmOffset + 4 + pcmCountNew * 2;
                if (pcmCountNew >= 0 && (expectedNewLength == buf.Length || expectedNewLength + 8 == buf.Length))
                {
                    isLookingAtOther = buf[offset++] != 0;
                    pcmCount = ReadInt(buf, ref offset);
                    parsedAsNew = true;
                }
            }

            if (!parsedAsNew)
            {
                if (!canReadOld)
                    return null;

                pcmCount = ReadInt(buf, ref offset);
            }

            if (buf.Length < offset + pcmCount * 2)
            {
                Debug.LogWarning($"[VoicePhraseSync] Buffer too short: expected {offset + pcmCount * 2}, got {buf.Length}");
                return null;
            }

            float[] pcm = new float[pcmCount];
            for (int i = 0; i < pcmCount; i++)
            {
                short s = (short)(buf[offset] | (buf[offset + 1] << 8));
                offset += 2;
                pcm[i] = s / 32767f;
            }

            double recordedAt = 0.0;
            if (buf.Length >= offset + 8)
                recordedAt = ReadDouble(buf, ref offset);

            var context = new VoicePhraseContext
            {
                Position = position,
                LookDirection = lookDir,
                ActionState = actionState,
                HeldItemId = heldItemId,
                IsNearOtherPlayer = isNear,
                IsLookingAtOtherPlayer = isLookingAtOther
            };

            return new VoicePhrase(phraseId, sourcePlayerId, pcm, sampleRate, channels, context, recordedAt);
        }

        private static VoicePhrase DeserializeUpload(byte[] buf)
        {
            return DeserializeCanonical(buf);
        }

        // ── Binary helpers ──────────────────────────────────────────────────

        private static void WriteInt(byte[] buf, ref int offset, int value)
        {
            buf[offset++] = (byte)(value & 0xFF);
            buf[offset++] = (byte)((value >> 8) & 0xFF);
            buf[offset++] = (byte)((value >> 16) & 0xFF);
            buf[offset++] = (byte)((value >> 24) & 0xFF);
        }

        private static int ReadInt(byte[] buf, ref int offset)
        {
            int v = buf[offset] | (buf[offset + 1] << 8) | (buf[offset + 2] << 16) | (buf[offset + 3] << 24);
            offset += 4;
            return v;
        }

        private static int ReadIntAt(byte[] buf, int offset)
        {
            return buf[offset] | (buf[offset + 1] << 8) | (buf[offset + 2] << 16) | (buf[offset + 3] << 24);
        }

        private static void WriteDouble(byte[] buf, ref int offset, double value)
        {
            byte[] bytes = BitConverter.GetBytes(value);
            Array.Copy(bytes, 0, buf, offset, 8);
            offset += 8;
        }

        private static double ReadDouble(byte[] buf, ref int offset)
        {
            double value = BitConverter.ToDouble(buf, offset);
            offset += 8;
            return value;
        }

        private static void WriteVector3(byte[] buf, ref int offset, Vector3 v)
        {
            WriteFloat(buf, ref offset, v.x);
            WriteFloat(buf, ref offset, v.y);
            WriteFloat(buf, ref offset, v.z);
        }

        private static Vector3 ReadVector3(byte[] buf, ref int offset)
        {
            float x = ReadFloat(buf, ref offset);
            float y = ReadFloat(buf, ref offset);
            float z = ReadFloat(buf, ref offset);
            return new Vector3(x, y, z);
        }

        private static void WriteFloat(byte[] buf, ref int offset, float value)
        {
            byte[] bytes = BitConverter.GetBytes(value);
            Array.Copy(bytes, 0, buf, offset, 4);
            offset += 4;
        }

        private static float ReadFloat(byte[] buf, ref int offset)
        {
            float v = BitConverter.ToSingle(buf, offset);
            offset += 4;
            return v;
        }
    }
}
