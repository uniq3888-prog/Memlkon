using System;
using MimesisClone.Networking;
using UnityEngine;

namespace MimesisClone.Services
{
    public class PhotonFusionRoomConnector : IRoomConnector
    {
        private readonly IFusionSession _session;
        private string _roomCode;

        public PhotonFusionRoomConnector(IFusionSession session)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
        }

        public void HostRoom()
        {
            _roomCode = GenerateRoomCode();
            Debug.Log("[RoomConnector] Host room: " + _roomCode);
            _session.StartHost(_roomCode);
        }

        public void JoinRoom(string roomCode)
        {
            _roomCode = roomCode;
            Debug.Log("[RoomConnector] Join room: " + roomCode);
            _session.StartClient(roomCode);
        }

        public string GetCurrentRoomCode()
        {
            return _roomCode;
        }

        private static string GenerateRoomCode()
        {
            const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
            var rand = new System.Random();
            char[] chars = new char[4];
            for (int i = 0; i < chars.Length; i++)
                chars[i] = alphabet[rand.Next(alphabet.Length)];
            return new string(chars);
        }
    }
}
