namespace MimesisClone.Services
{
    public interface IPlayerProfileService
    {
        string Nickname { get; }
        string SetNickname(string nickname);
    }
}
