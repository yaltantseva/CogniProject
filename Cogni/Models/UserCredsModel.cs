namespace Cogni.Models;

public class UserCredsModel
{
    public int Id { get; set; }
    public string RoleName { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public byte[] Salt { get; set; } = Array.Empty<byte>();
}