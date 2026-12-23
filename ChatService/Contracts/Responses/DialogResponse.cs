using System;
using System.Collections.Generic;
using ChatService.Models;

namespace ChatService.Contracts.Responses;

public class DialogResponse
{
    public Guid ChatId { get; set; }
    public string Name { get; set; } = string.Empty;
    public int OwnerId { get; set; }
    public bool IsDm { get; set; }
    public List<int> Members { get; set; } = new();
    public LastMessageDto? LastMessage { get; set; }
    
    // Поле, которое мы будем брать из Redis (или из БД, если в Redis пусто)
    public int UnreadCount { get; set; }
}