namespace Cogni.Contracts.Requests;

public class GetOnlineStatusesRequest
{
    public List<int> UserIds { get; set; } = new();
}
