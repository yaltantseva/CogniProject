namespace Cogni.Models;

public class AuthedUserModel {
    public int Id {get; set;}
    public string Name {get; set;} = string.Empty;
    public string Surname {get; set;} = string.Empty;
    public string? Description {get; set;}
    public string? Image {get; set;}
    public string? BannerImage {get; set;}
    public string TypeMbti {get; set;} = string.Empty;
    public string Role {get; set;} = string.Empty;
    public int? LastLogin {get; set;}
    public string AccessToken {get; set;} = string.Empty;
    public string RefreshToken {get; set;} = string.Empty;
    public int AccessTokenExpireTime {get; set;}
    public int RefreshTokenExpiryTime {get; set;}
}