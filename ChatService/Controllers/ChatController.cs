using System.Security.Claims;
using ChatService.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ChatService.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class ChatController : ControllerBase
{
    private readonly IChatService _chatService;

    public ChatController(IChatService chatService)
    {
        _chatService = chatService;
    }

    /// <summary>
    /// Возвращает список диалогов с актуальным счетчиком непрочитанных (из Redis).
    /// </summary>
    [HttpGet("dialogs")]
    public async Task<ActionResult<List<Contracts.Responses.DialogResponse>>> GetDialogs()
    {
        // Достаем ID пользователя из токена. 
        // В твоем проекте это может быть ClaimTypes.NameIdentifier или кастомный "id".
        var userId = User.FindFirst("id")?.Value ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        
        if (string.IsNullOrEmpty(userId))
            return Unauthorized();

        var dialogs = await _chatService.GetDialogsAsync(userId);
        return Ok(dialogs);
    }
}