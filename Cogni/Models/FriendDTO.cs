namespace Cogni.Models;
public class FriendDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Surname { get; set; } = string.Empty;
    public string? PicUrl { get; set; }
    public int Mbti { get; set; }
    public int? CompatibilityPercentage { get; set; }
}
