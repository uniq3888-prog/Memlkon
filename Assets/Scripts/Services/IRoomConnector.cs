namespace MimesisClone.Services
{
    public interface IRoomConnector
    {
        void HostRoom();
        void JoinRoom(string roomCode);
        string GetCurrentRoomCode();
    }
}
