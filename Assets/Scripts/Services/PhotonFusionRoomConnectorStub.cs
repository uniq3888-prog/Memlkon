using System;
using UnityEngine;

namespace MimesisClone.Services
{
    public class PhotonFusionRoomConnectorStub : IRoomConnector
    {
        private string _roomCode = "TEST";

        public void HostRoom()
        {
            _roomCode = GenerateRoomCode();
            Debug.Log("[RoomConnector] Host room: " + _roomCode);
        }

        public void JoinRoom(string roomCode)
        {
            Debug.Log("[RoomConnector] Join room: " + roomCode);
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
