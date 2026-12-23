namespace Cogni.Models;

public class PublicUserModel
{
    public int Id {get; set;}
    public string Name {get; set;} = string.Empty;
    public string Surname {get; set;} = string.Empty;
    public string? Description {get; set;}
    public string? Image {get; set;}
    public string? BannerImage {get; set;}
    public string TypeMbti {get; set;} = string.Empty;
    public string? ActiveAvatar {get; set;}
    public int? LastLogin {get; set;}
    public int? LastSeenAt {get; set;}

}
